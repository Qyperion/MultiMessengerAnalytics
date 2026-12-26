using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

using TL;
using TL.Methods;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public sealed class WTelegramSignInTests : IDisposable
{
    private const string Phone = "+15550100001";
    private const string AnotherPhone = "+15550100002";
    private const string WrongCode = "00001";
    private const string RightCode = "12345";
    private const int DataCenter = 2;

    // Far above what a step takes, retries of the connection included.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    // The prime Telegram itself offers: the client knows it, and would spend seconds on checking another.
    private const string TelegramsPrime =
        "C71CAEB9C6B1C9048E6C522F70F13F73980D40238E3E21C14934D037563D930F48198A0AA7C14058229493D22530F4DB" +
        "FA336F6E0AC925139543AED44CCE7C3720FD51F69458705AC68CD4FE6B6B13ABDC9746512969328454F18FAF8C595F64" +
        "2477FE96BB2A941D5BCD1D4AC8CC49880708FA9B378E3C4F3A9060BEE67CF9A4A4A695811051907E162753B56B0F6B41" +
        "0DBA74D8A84B2A14B3144E0EF1284754FD17ED950D5965B4B9DD46582DB1178D169C6BC465B0D6FF9CA3928FEF5B9AE4" +
        "E418FC15E83EBEA0F87FA9FF5EED70050DED2849F47BF959D956850CE929851F0D8115F635B105EE2E4E15D04B2454BF" +
        "6F4FADF034B10403119CD8E3B92FCC5B";

    private readonly List<string> _phonesAsked = [];
    private readonly LoopbackTelegramClient _client;
    private readonly TelegramDataProvider _provider;
    private Auth_SentCode _sentCode = new() { type = new Auth_SentCodeTypeApp { length = 5 }, phone_code_hash = "hash", timeout = 60 };
    private object _answerToPassword = new Auth_Authorization { user = new User { id = 42, phone = Phone[1..] } };
    private Func<Auth_SignIn, object?> _answerToCode = signIn => signIn.phone_code == RightCode
        ? new Auth_Authorization { user = new User { id = 42, phone = Phone[1..] } }
        : new RpcException(400, "PHONE_CODE_INVALID");

    public WTelegramSignInTests()
    {
        _client = new LoopbackTelegramClient(DataCenter, Answer);
        var apiClient = new WTelegramApiClient(_client);
        _provider = new TelegramDataProvider(new ReconnectingTelegramApiClient(apiClient, apiClient.ReopenIfLostAsync));
    }

    private static CancellationToken TestEnd => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ANumberTelegramDoesNotKnow_LeavesTheNextOneToBeAsked()
    {
        // Act
        var unknown = () => SendCodeAsync("+15550100404");

        // Assert
        (await unknown.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.InvalidPhone);
        (await SendCodeAsync(AnotherPhone)).Should().BeOfType<PhoneCodeAuthProvider>();
        _phonesAsked.Should().Equal("+15550100404", AnotherPhone);
    }

    [Fact]
    public async Task ANumber_SentWhileTheNetworkIsDown_GoesOutOnceItIsBack()
    {
        // Arrange
        _client.IsNetworkUp = false;

        // Act
        var sending = SendCodeAsync(Phone);
        while (_client.Addresses.Count == 0)
            await Task.Delay(TimeSpan.FromMilliseconds(5), TestEnd);
        _client.IsNetworkUp = true;

        // Assert
        (await sending).Should().BeOfType<PhoneCodeAuthProvider>();
    }

    [Fact]
    public async Task AWrongCode_LeavesTheRightOneToBeTyped()
    {
        // Arrange
        await SendCodeAsync(Phone);

        // Act
        var wrong = () => AcceptCodeAsync(WrongCode);

        // Assert
        await wrong.Should().ThrowAsync<InvalidVerificationCodeException>();
        (await AcceptCodeAsync(RightCode)).Should().BeNull("the sign-in is complete");
        _provider.IsAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task ThreeWrongCodes_EndTheLogin_AndNoLaterCodeIsTakenForWrong()
    {
        // Arrange
        await SendCodeAsync(Phone);
        var wrong = () => AcceptCodeAsync(WrongCode);
        await wrong.Should().ThrowAsync<InvalidVerificationCodeException>();
        await wrong.Should().ThrowAsync<InvalidVerificationCodeException>();

        // Act
        var right = () => AcceptCodeAsync(RightCode);

        // Assert
        (await wrong.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.CodeExpired);
        (await right.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.CodeExpired);
        _phonesAsked.Should().Equal([Phone], "a code is never sent as a number");
    }

    [Fact]
    public async Task ACode_TypedAfterTheConnectionWasLost_SignsInOverANewOne()
    {
        // Arrange
        await SendCodeAsync(Phone);
        await _client.DropConnectionAsync().WaitAsync(Patience, TestEnd);

        // Act
        await AcceptCodeAsync(RightCode);

        // Assert
        _provider.IsAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task ACodeUnderway_WhenTheConnectionDrops_EndsTheLogin()
    {
        // Arrange
        await SendCodeAsync(Phone);
        _answerToCode = _ => null;
        var accepting = AcceptCodeAsync(RightCode);

        // Act: a code still on its way out fails itself, and then the client tells of no lost connection
        _ = _client.DropConnectionAsync();

        // Assert
        var ended = () => accepting;
        (await ended.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.CodeExpired);
    }

    [Fact]
    public async Task ANumberWithNoAccount_NeverGetsOneNamedAfterTheNextCode()
    {
        // Arrange
        await SendCodeAsync(Phone);
        _answerToCode = _ => new Auth_AuthorizationSignUpRequired();

        // Act
        var code = () => AcceptCodeAsync(RightCode);

        // Assert
        (await code.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.UnsupportedStep);
        (await code.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.CodeExpired);
        _client.Asked.Should().NotContain(nameof(Auth_SignUp));
    }

    [Fact]
    public async Task AnAccountWithAPassword_IsAskedForItWithItsHint_AndSignsIn()
    {
        // Arrange
        await SendCodeAsync(Phone);
        _answerToCode = _ => new RpcException(401, "SESSION_PASSWORD_NEEDED");

        // Act
        var next = await AcceptCodeAsync(RightCode);
        var end = await AcceptPasswordAsync("right");

        // Assert
        next.Should().BeOfType<PasswordAuthProvider>().Which.Hint.Should().Be("first pet");
        end.Should().BeNull("the sign-in is complete");
        _provider.IsAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task AWrongPassword_LeavesTheRightOneToBeTyped()
    {
        // Arrange
        var signedIn = _answerToPassword;
        await SendCodeAsync(Phone);
        _answerToCode = _ => new RpcException(401, "SESSION_PASSWORD_NEEDED");
        _answerToPassword = new RpcException(400, "PASSWORD_HASH_INVALID");
        await AcceptCodeAsync(RightCode);

        // Act
        var wrong = () => AcceptPasswordAsync("wrong");

        // Assert
        await wrong.Should().ThrowAsync<InvalidPasswordException>();
        _answerToPassword = signedIn;
        (await AcceptPasswordAsync("right")).Should().BeNull();
        _provider.IsAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task ACode_AskedForAgain_ComesTheOtherWayTelegramOffered()
    {
        // Arrange
        _sentCode = new Auth_SentCode
        {
            flags = Auth_SentCode.Flags.has_next_type,
            type = new Auth_SentCodeTypeApp { length = 5 },
            phone_code_hash = "hash",
            next_type = Auth_CodeType.Sms,
        };
        var first = await SendCodeAsync(Phone);

        // Act
        var second = await NextAsync(new ResendCodeAuthProvider(Phone));

        // Assert
        first.Should().BeOfType<PhoneCodeAuthProvider>().Which.Delivery.Should().BeEquivalentTo(new { Channel = CodeChannel.App });
        second.Should().BeOfType<PhoneCodeAuthProvider>().Which.Delivery.Should().BeEquivalentTo(new { Channel = CodeChannel.Sms });
        _client.Asked.Should().ContainSingle(asked => asked == nameof(Auth_ResendCode));
    }

    private Task<IAuthProvider?> SendCodeAsync(string phone) => NextAsync(new PhoneAuthProvider(phone));

    private Task<IAuthProvider?> AcceptCodeAsync(string code) => NextAsync(new PhoneCodeAuthProvider(Phone) { Code = code });

    private Task<IAuthProvider?> AcceptPasswordAsync(string password) => NextAsync(new PasswordAuthProvider(Phone) { Password = password });

    private Task<IAuthProvider?> NextAsync(IAuthProvider step) => _provider.GetNextAuthProvider(step, TestEnd).WaitAsync(Patience, TestEnd);

    private object? Answer(object query)
    {
        switch (query)
        {
            case Auth_SendCode { phone_number: var phone }:
                _phonesAsked.Add(phone);
                return phone is Phone or AnotherPhone
                    ? _sentCode
                    : new RpcException(400, "PHONE_NUMBER_INVALID");
            case Auth_SignIn signIn:
                return _answerToCode(signIn);
            case Auth_ResendCode:
                return new Auth_SentCode { type = new Auth_SentCodeTypeSms { length = 5 }, phone_code_hash = "hash" };
            case Account_GetPassword:
                return new Account_Password
                {
                    flags = Account_Password.Flags.has_password,
                    hint = "first pet",
                    current_algo = new PasswordKdfAlgoSHA256SHA256PBKDF2HMACSHA512iter100000SHA256ModPow
                    {
                        salt1 = [1],
                        salt2 = [2],
                        g = 3,
                        p = Convert.FromHexString(TelegramsPrime),
                    },
                    srp_B = [.. Enumerable.Repeat((byte)0x55, TelegramsPrime.Length / 2)],
                    srp_id = 1,
                };
            case Auth_CheckPassword:
                return _answerToPassword;
            default:
                return new RpcException(400, "NOT_EXPECTED");
        }
    }

    public void Dispose()
    {
        _client.CloseServer();
        _provider.Dispose();
    }
}

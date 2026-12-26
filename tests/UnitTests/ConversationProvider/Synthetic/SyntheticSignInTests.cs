using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Synthetic;

public class SyntheticSignInTests
{
    [Fact]
    public async Task ANumberOfAScenario_IsSentACodeOfItsLength()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var step = await provider.GetNextAuthProvider(new PhoneAuthProvider(SyntheticScenarios.Normal.Phone), TestContext.Current.CancellationToken);

        // Assert
        step.Should().BeOfType<PhoneCodeAuthProvider>().Which.Delivery.Should().Be(new CodeDelivery(CodeChannel.Sms, SyntheticScenarios.Code.Length));
        provider.IsAuthorized.Should().BeFalse();
    }

    [Fact]
    public async Task ANumberOfNoScenario_IsTurnedDownAsAnUnknownNumber()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var signIn = () => provider.GetNextAuthProvider(new PhoneAuthProvider("+9990000999"), TestContext.Current.CancellationToken);

        // Assert
        (await signIn.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.InvalidPhone);
    }

    [Fact]
    public async Task AWrongCode_FailsTheStepAsTheLiveProviderDoes_AndTheRightOneAfterItSignsIn()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        var codeStep = (await provider.GetNextAuthProvider(new PhoneAuthProvider(SyntheticScenarios.Normal.Phone), TestContext.Current.CancellationToken))
            .Should().BeOfType<PhoneCodeAuthProvider>().Which;
        codeStep.Code = "13579";
        var wrong = () => provider.GetNextAuthProvider(codeStep, TestContext.Current.CancellationToken);
        await wrong.Should().ThrowAsync<InvalidVerificationCodeException>();

        // Act
        codeStep.Code = SyntheticScenarios.Code;
        var next = await provider.GetNextAuthProvider(codeStep, TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeNull("the account asks for no password");
        provider.IsAuthorized.Should().BeTrue();
        (await cache.GetAuth(SyntheticDataProvider.SignInKey)).Should().NotBeNull();
    }

    [Fact]
    public async Task AGuardedAccount_AsksForThePasswordAfterTheCode_AndTurnsDownAWrongOne()
    {
        // Arrange
        var provider = await OpenAsync();
        var codeStep = (await provider.GetNextAuthProvider(new PhoneAuthProvider(SyntheticScenarios.Guarded.Phone), TestContext.Current.CancellationToken))
            .Should().BeOfType<PhoneCodeAuthProvider>().Which;
        codeStep.Code = SyntheticScenarios.Code;
        var passwordStep = (await provider.GetNextAuthProvider(codeStep, TestContext.Current.CancellationToken))
            .Should().BeOfType<PasswordAuthProvider>().Which;
        passwordStep.Password = "not the password";
        var wrong = () => provider.GetNextAuthProvider(passwordStep, TestContext.Current.CancellationToken);
        await wrong.Should().ThrowAsync<InvalidPasswordException>();

        // Act
        passwordStep.Password = SyntheticScenarios.Password;
        var next = await provider.GetNextAuthProvider(passwordStep, TestContext.Current.CancellationToken);

        // Assert
        passwordStep.Hint.Should().Be(SyntheticScenarios.PasswordHint);
        next.Should().BeNull();
        provider.IsAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task ASessionOpenedAgainOverItsCache_IsSignedInAsTheSameAccount()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var signedIn = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Guarded, cache);
        var owner = await signedIn.GetUserInfo(TestContext.Current.CancellationToken);

        // Act
        var reopened = await SyntheticDataProvider.OpenAsync("session-of-a-test", cache, new RecordingApiCallRecorder());

        // Assert
        reopened.IsAuthorized.Should().BeTrue();
        reopened.Scenario.Should().Be(SyntheticScenarios.Guarded);
        (await reopened.GetUserInfo(TestContext.Current.CancellationToken)).Id.Id.Should().Be(owner.Id.Id);
    }

    [Fact]
    public async Task TheSameNumber_IsTheSameAccount_AndAnotherNumberAnother()
    {
        // Arrange
        var first = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var second = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var other = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Slow);

        // Act
        var owners = await Task.WhenAll(new[] { first, second, other }.Select(provider => provider.GetUserInfo(TestContext.Current.CancellationToken)));

        // Assert
        owners[0].Id.Id.Should().Be(owners[1].Id.Id);
        owners[0].Id.Id.Should().NotBe(owners[2].Id.Id);
        owners[0].FullName.Should().NotBe(owners[2].FullName, "the sign-in page tells the accounts apart by name");
        owners[0].Phone.Should().Be(SyntheticScenarios.Normal.Phone);
    }

    [Fact]
    public void EveryScenario_HasANumberAndAnAccountOfItsOwn()
    {
        // Act
        var scenarios = SyntheticScenarios.All;

        // Assert
        scenarios.Select(scenario => scenario.Phone).Should().OnlyHaveUniqueItems();
        scenarios.Select(scenario => scenario.AccountId).Should().OnlyHaveUniqueItems();
        scenarios.Select(scenario => scenario.Name).Should().OnlyHaveUniqueItems();
        scenarios.Should().OnlyContain(scenario => SyntheticScenarios.ByPhone(scenario.Phone) == scenario);
    }

    [Fact]
    public async Task BeforeTheSignInEnds_NoDataIsGiven()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var read = () => provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        await read.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task EveryCall_GoesIntoTheDiagnosticsLog_UnderTheProvidersName_WithoutTheCode()
    {
        // Arrange
        var recorder = new RecordingApiCallRecorder();
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal, recorder: recorder);

        // Act
        var conversations = await SyntheticSessions.ConversationsAsync(provider);
        await SyntheticSessions.HistoryAsync(provider, conversations[0].InputPeer);

        // Assert
        recorder.Records.Should().OnlyContain(record => record.Provider == SyntheticConversationProviderInfo.Name && record.Status == ApiCallStatus.Success);
        recorder.Records.Select(record => record.Operation).Should().ContainInOrder("SendCode", "AcceptCode", "GetUserConversations", "GetLastMessageContainer", "GetHistoryPage");
        recorder.Records.Should().NotContain(record => record.Parameters != null && record.Parameters.Contains(SyntheticScenarios.Code, StringComparison.Ordinal));
        recorder.Records.Should().NotContain(record => record.Parameters != null
            && record.Parameters.Contains(SyntheticScenarios.Normal.Phone, StringComparison.Ordinal));
    }

    private static Task<SyntheticDataProvider> OpenAsync(RecordingConversationProviderCache? cache = null) =>
        SyntheticDataProvider.OpenAsync("session-of-a-test", cache ?? new RecordingConversationProviderCache(), new RecordingApiCallRecorder());
}

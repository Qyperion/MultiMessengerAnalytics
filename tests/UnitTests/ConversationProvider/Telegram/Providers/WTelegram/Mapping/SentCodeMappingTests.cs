using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class SentCodeMappingTests
{
    private static readonly DateTime ReceivedAtUtc = new(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc);

    public static TheoryData<Auth_SentCodeType, CodeChannel?, int?> SentCodeTypes => new()
    {
        { new Auth_SentCodeTypeApp { length = 5 }, CodeChannel.App, 5 },
        { new Auth_SentCodeTypeSms { length = 6 }, CodeChannel.Sms, 6 },
        { new Auth_SentCodeTypeFirebaseSms { length = 5 }, CodeChannel.Sms, 5 },
        { new Auth_SentCodeTypeSmsWord(), CodeChannel.Sms, null },
        { new Auth_SentCodeTypeSmsPhrase(), CodeChannel.Sms, null },
        { new Auth_SentCodeTypeFragmentSms { length = 5, url = "https://fragment.com" }, CodeChannel.Fragment, 5 },
        { new Auth_SentCodeTypeCall { length = 5 }, CodeChannel.Call, 5 },
        { new Auth_SentCodeTypeMissedCall { length = 4, prefix = "+38" }, CodeChannel.Call, 4 },
        { new Auth_SentCodeTypeFlashCall { pattern = "*" }, CodeChannel.Call, null },
        { new Auth_SentCodeTypeEmailCode { length = 6, email_pattern = "a***@example.com" }, CodeChannel.Email, 6 },
    };

    [Theory]
    [MemberData(nameof(SentCodeTypes))]
    public void ToDelivery_NamesTheChannelAndCodeLength(Auth_SentCodeType type, CodeChannel? channel, int? codeLength)
    {
        // Act
        var delivery = SentCodeMapping.ToDelivery(new Auth_SentCode { type = type }, ReceivedAtUtc);

        // Assert
        delivery.Channel.Should().Be(channel);
        delivery.CodeLength.Should().Be(codeLength);
    }

    public static TheoryData<Auth_SentCodeType, bool> CodeKinds => new()
    {
        { new Auth_SentCodeTypeSmsWord(), true },
        { new Auth_SentCodeTypeSmsPhrase { beginning = "Blue" }, true },
        { new Auth_SentCodeTypeSms { length = 5 }, false },
        { new Auth_SentCodeTypeFirebaseSms { length = 6 }, false },
        { new Auth_SentCodeTypeMissedCall { length = 4, prefix = "+38" }, false },
        { new Auth_SentCodeTypeApp(), false },
    };

    [Theory]
    [MemberData(nameof(CodeKinds))]
    public void ToDelivery_TellsACodeOfWordsFromDigits(Auth_SentCodeType type, bool codeIsText)
    {
        // Act
        var delivery = SentCodeMapping.ToDelivery(new Auth_SentCode { type = type }, ReceivedAtUtc);

        // Assert
        delivery.CodeIsText.Should().Be(codeIsText);
    }

    [Fact]
    public void ToDelivery_ZeroLength_LeavesTheLengthUnknown()
    {
        // Act
        var delivery = SentCodeMapping.ToDelivery(new Auth_SentCode { type = new Auth_SentCodeTypeApp() }, ReceivedAtUtc);

        // Assert
        delivery.CodeLength.Should().BeNull();
    }

    [Theory]
    [InlineData(Auth_CodeType.Sms, CodeChannel.Sms)]
    [InlineData(Auth_CodeType.Call, CodeChannel.Call)]
    [InlineData(Auth_CodeType.MissedCall, CodeChannel.Call)]
    [InlineData(Auth_CodeType.FragmentSms, CodeChannel.Fragment)]
    public void ToDelivery_NextType_NamesTheResendChannelAfterTheTimeout(Auth_CodeType nextType, CodeChannel resendChannel)
    {
        // Arrange
        var sentCode = new Auth_SentCode { type = new Auth_SentCodeTypeApp { length = 5 }, next_type = nextType, timeout = 42 };

        // Act
        var delivery = SentCodeMapping.ToDelivery(sentCode, ReceivedAtUtc);

        // Assert
        delivery.ResendChannel.Should().Be(resendChannel);
        delivery.ResendAvailableAtUtc.Should().Be(ReceivedAtUtc.AddSeconds(42));
    }

    [Fact]
    public void ToDelivery_NoNextType_OffersNoResend()
    {
        // Act
        var delivery = SentCodeMapping.ToDelivery(new Auth_SentCode { type = new Auth_SentCodeTypeApp { length = 5 } }, ReceivedAtUtc);

        // Assert
        delivery.ResendChannel.Should().BeNull();
    }
}

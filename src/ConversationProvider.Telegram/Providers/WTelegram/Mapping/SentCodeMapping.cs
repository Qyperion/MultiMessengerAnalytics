using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public static class SentCodeMapping
{
    public static CodeDelivery ToDelivery(Auth_SentCode sentCode, DateTime receivedAtUtc) =>
        new(Channel(sentCode.type), CodeLength(sentCode.type))
        {
            CodeIsText = sentCode.type is Auth_SentCodeTypeSmsWord or Auth_SentCodeTypeSmsPhrase,
            ResendChannel = Channel(sentCode.next_type),
            ResendAvailableAtUtc = receivedAtUtc.AddSeconds(sentCode.timeout),
        };

    // Subtypes come first: FragmentSms and FirebaseSms extend Sms, MissedCall extends Call.
    private static CodeChannel? Channel(Auth_SentCodeType type) => type switch
    {
        Auth_SentCodeTypeApp => CodeChannel.App,
        Auth_SentCodeTypeFragmentSms => CodeChannel.Fragment,
        Auth_SentCodeTypeSms or Auth_SentCodeTypeSmsWord or Auth_SentCodeTypeSmsPhrase => CodeChannel.Sms,
        Auth_SentCodeTypeCall or Auth_SentCodeTypeFlashCall => CodeChannel.Call,
        Auth_SentCodeTypeEmailCode or Auth_SentCodeTypeSetUpEmailRequired => CodeChannel.Email,
        _ => null,
    };

    private static CodeChannel? Channel(Auth_CodeType type) => type switch
    {
        Auth_CodeType.Sms => CodeChannel.Sms,
        Auth_CodeType.Call or Auth_CodeType.FlashCall or Auth_CodeType.MissedCall => CodeChannel.Call,
        Auth_CodeType.FragmentSms => CodeChannel.Fragment,
        _ => null,
    };

    private static int? CodeLength(Auth_SentCodeType type)
    {
        var length = type switch
        {
            Auth_SentCodeTypeApp app => app.length,
            Auth_SentCodeTypeSms sms => sms.length,
            Auth_SentCodeTypeCall call => call.length,
            Auth_SentCodeTypeEmailCode email => email.length,
            _ => 0,
        };
        return length > 0 ? length : null;
    }
}

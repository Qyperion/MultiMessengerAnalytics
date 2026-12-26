namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

/// <summary>Where the export was made: each writes its lines its own way and tells different things.</summary>
public enum WhatsAppSource
{
    /// <summary>Lines <c>date, time - Author: text</c>, the date as the phone's region writes it, no seconds.</summary>
    Android,

    /// <summary><c>chat.txt</c> in a ZIP, lines <c>[M/D/YY, h:mm:ss AM] Author: text</c> whatever the language.</summary>
    Web,

    /// <summary>Lines <c>[date, time] Author: text</c>, each message ending with a carriage return and a line feed and a
    /// line break within one with a bare line feed.</summary>
    IPhone,
}

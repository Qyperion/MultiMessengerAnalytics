namespace MultiMessengerAnalytics.TestData.Scenario;

public enum ChatKind
{
    /// <summary>The owner and one other person.</summary>
    Private,

    /// <summary>The owner and a bot.</summary>
    Bot,

    /// <summary>The owner's notes to themself.</summary>
    Self,

    Group,

    /// <summary>Posts to subscribers.</summary>
    Channel,

    /// <summary>A group the messenger keeps apart from an ordinary one, as Telegram does a supergroup.</summary>
    Community,
}

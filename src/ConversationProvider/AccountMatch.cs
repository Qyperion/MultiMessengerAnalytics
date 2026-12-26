namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>What the data of two sessions tells of whether they are of one account.</summary>
public enum AccountMatch
{
    /// <summary>The data does not tell.</summary>
    Unknown,
    Same,
    Different,
}

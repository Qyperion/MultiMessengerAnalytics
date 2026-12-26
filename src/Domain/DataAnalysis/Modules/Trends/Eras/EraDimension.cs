namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

public enum EraDimension
{
    /// <summary>Messages in the step.</summary>
    Volume,

    /// <summary>The first participant's share of the messages, 0–1; a chat of two only.</summary>
    Balance,

    /// <summary>The median answer within a session, in minutes.</summary>
    ReplyTime,

    /// <summary>The first participant's share of the restarts after a silence, 0–1; a chat of two only.</summary>
    Initiative,

    /// <summary>Chars per text message.</summary>
    MessageLength,

    /// <summary>Distinct authors in the step; a group only.</summary>
    ActiveMembers,
}

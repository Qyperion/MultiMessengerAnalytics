namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

public enum ChatSignalKind
{
    Quiet,
    Cooling,
    Busier,
    Returned,
    Newcomer,
    Streak,
    Milestone,
}

/// <summary>Days already follow the day boundary: they come from the summaries' MessagesPerDay.</summary>
/// <param name="Strength">0..1: 1 − 1 / r for a threshold exceeded r times. Comparable across kinds only for picking
/// the most notable few.</param>
public abstract record ChatSignal(GlobalChatRef Chat, double Strength)
{
    public abstract ChatSignalKind Kind { get; }
}

public enum QuietRule
{
    LongTermRhythm,
    ExpectedMessages,
}

/// <summary>Only after a steady year; the stronger rule names the sentence, both numbers are always there.</summary>
/// <param name="TypicalGapDays">History days per active day.</param>
public sealed record QuietSignal(
    GlobalChatRef Chat,
    double Strength,
    int QuietDays,
    QuietRule Rule,
    double TypicalGapDays,
    double ExpectedMessages) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Quiet;
}

/// <param name="UsualMessagesPerMonth">The median 365/12-day month of the year before the window.</param>
public sealed record CoolingSignal(
    GlobalChatRef Chat,
    double Strength,
    int RecentMessagesCount,
    double RecentMessagesPerMonth,
    double UsualMessagesPerMonth) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Cooling;
}

/// <param name="Since">Null when no earlier month was as busy: the busiest ever.</param>
public sealed record BusierSignal(
    GlobalChatRef Chat,
    double Strength,
    DateTime Month,
    int MessagesCount,
    DateTime? Since) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Busier;
}

public sealed record ReturnedSignal(
    GlobalChatRef Chat,
    double Strength,
    int PauseDays,
    DateTime BackOn,
    int MessagesSinceCount) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Returned;
}

/// <param name="Rank">1-based, by messages in the newcomer window.</param>
public sealed record NewcomerSignal(
    GlobalChatRef Chat,
    double Strength,
    DateTime FirstDay,
    int Rank) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Newcomer;
}

/// <summary>The run may end on the scope's last active day or the day before.</summary>
/// <param name="LongestSince">Null when no earlier run was as long: the longest ever.</param>
public sealed record StreakSignal(
    GlobalChatRef Chat,
    double Strength,
    int Days,
    DateTime? LongestSince) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Streak;
}

public sealed record MilestoneSignal(
    GlobalChatRef Chat,
    double Strength,
    int Milestone,
    DateTime CrossedOn) : ChatSignal(Chat, Strength)
{
    public override ChatSignalKind Kind => ChatSignalKind.Milestone;
}

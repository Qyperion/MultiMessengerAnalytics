namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Ranking-eligible chats only, while the merged year totals still count every chat.</summary>
public sealed record ChatOfTheYearEntry
{
    public int Year { get; init; }
    public required GlobalChatRef Chat { get; init; }
    public int MessagesCount { get; init; }
}

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Ids are only unique within a kind, so the kind always travels with the id.</summary>
public sealed record GlobalChatRef
{
    public required string DialogId { get; init; }
    public DialogKind DialogKind { get; init; }
    public required string Name { get; init; }

    public static GlobalChatRef Of(ChatSummary summary) => new()
    {
        DialogId = summary.DialogId,
        DialogKind = summary.DialogKind,
        Name = summary.Name,
    };
}

/// <summary>Ties go to the earlier date, then to the ordinal (kind, id) of the chat.</summary>
public sealed record GlobalRecords
{
    public GlobalDayRecord? BiggestMergedDay { get; init; }

    public GlobalChatDayRecord? BiggestSingleChatDay { get; init; }

    public GlobalLongestMessageRecord? LongestMessage { get; init; }
    public GlobalLongestCallRecord? LongestCall { get; init; }

    public GlobalStreakRecord? LongestMergedStreak { get; init; }

    public GlobalChatStreakRecord? LongestSingleChatStreak { get; init; }
    public GlobalMostReactedRecord? MostReactedMessage { get; init; }

    /// <summary>Cut at the first non-common word: the record is the first word shown, common words on or off.</summary>
    public IReadOnlyList<GlobalTopTokenRecord> TopWords { get; init; } = [];

    public GlobalTopTokenRecord? TopEmoji { get; init; }

    public GlobalOldestChatRecord? OldestChat { get; init; }

    public GlobalBusiestHourRecord? BusiestHour { get; init; }
}

public sealed record GlobalDayRecord
{
    public DateTime Date { get; init; }
    public int MessagesCount { get; init; }
}

public sealed record GlobalChatDayRecord
{
    public required GlobalChatRef Chat { get; init; }
    public DateTime Date { get; init; }
    public int MessagesCount { get; init; }
}

public sealed record GlobalLongestMessageRecord
{
    public required GlobalChatRef Chat { get; init; }
    public int Chars { get; init; }
    public required string TextPreview { get; init; }
    public bool? IsOwner { get; init; }
}

public sealed record GlobalLongestCallRecord
{
    public required GlobalChatRef Chat { get; init; }
    public int Seconds { get; init; }
}

public sealed record GlobalStreakRecord
{
    public int Days { get; init; }
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
}

public sealed record GlobalChatStreakRecord
{
    public required GlobalChatRef Chat { get; init; }
    public int Days { get; init; }
    public DateTime? Start { get; init; }
    public DateTime? End { get; init; }
}

public sealed record GlobalMostReactedRecord
{
    public required GlobalChatRef Chat { get; init; }
    public int ReactionsCount { get; init; }
    public required string TextPreview { get; init; }
}

public sealed record GlobalTopTokenRecord
{
    public required string Token { get; init; }
    public int Count { get; init; }
}

public sealed record GlobalOldestChatRecord
{
    public required GlobalChatRef Chat { get; init; }
    public DateTime FirstMessageDate { get; init; }
}

public sealed record GlobalBusiestHourRecord
{
    public int Hour { get; init; }
    public int MessagesCount { get; init; }
}

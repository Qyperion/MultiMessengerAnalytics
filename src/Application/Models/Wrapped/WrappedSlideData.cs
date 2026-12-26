using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Models.Wrapped;

public enum WrappedSlideKind
{
    Cover,

    BetweenYou,
    Shape,
    YearVsLast,
    FirstMessage,
    BiggestDay,
    LongestConversation,
    PhotoDay,
    LateNight,
    WhenYouTalk,

    WhoLeads,
    RepliesFaster,
    GoodMorning,
    Reactions,

    Words,
    WordsOfTheYears,
    LongestMessage,
    CornerOfTheInternet,

    Calls,
    LittleThings,
    Milestones,
    Poster,

    GroupYear,
    Podium,
    GroupBiggestDay,
    MessageOfTheYear,
    WhenGroupTalks,
    GroupWord,

    YourPlace,
    WhoYouTalkedWith,
    YourWords,
}

public sealed record WrappedSection(string Title)
{
    public static WrappedSection YourYear { get; } = new("Your year");
    public static WrappedSection YouTwo { get; } = new("You two");
    public static WrappedSection Words { get; } = new("Words");
    public static WrappedSection Finale { get; } = new("Finale");
    public static WrappedSection TheGroup { get; } = new("The group");
    public static WrappedSection You { get; } = new("You");
}

public enum WrappedTone
{
    Plain,
    Owner,
    Partner,
    Peak,
    Strong,
    Member,
}

/// <param name="Color">Set only for a <see cref="WrappedTone.Member"/> part.</param>
public sealed record WrappedTextPart(string Text, WrappedTone Tone, string? Color = null);

public sealed record WrappedText(IReadOnlyList<WrappedTextPart> Parts)
{
    public static implicit operator WrappedText(string text) => new([new WrappedTextPart(text, WrappedTone.Plain)]);

    public static WrappedText operator +(WrappedText left, WrappedText right) => new([.. left.Parts, .. right.Parts]);

    public override string ToString() => string.Concat(Parts.Select(part => part.Text));
}

public sealed record WrappedTile(string Label, string Value, string Caption, WrappedTone Tone = WrappedTone.Plain);

/// <summary>A part below its floor is null, so a slide never has to judge its data.</summary>
public sealed record WrappedSlideData
{
    public WrappedSlideKind Kind { get; init; }

    /// <summary>Null for the cover, which opens the deck before any section.</summary>
    public WrappedSection? Section { get; init; }

    public required WrappedYearData Data { get; init; }
    public required string Eyebrow { get; init; }
    public required WrappedText Headline { get; init; }
    public WrappedText? Lead { get; init; }

    /// <summary>Zero-based; null below two months with messages.</summary>
    public int? PeakMonth { get; init; }

    public TimePeriod? Silence { get; init; }

    public TimePeriod? Streak { get; init; }

    public WrappedSession? Session { get; init; }

    public WrappedMessage? Message { get; init; }

    public IReadOnlyList<WrappedTile> Tiles { get; init; } = [];

    public IReadOnlyList<WrappedText> Chips { get; init; } = [];
}

using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>How someone writes: what a style fingerprint tells people apart by.</summary>
/// <param name="Talk">How much of a group's talk is theirs, against the others' weights.</param>
/// <param name="Streak">The chance that they write the next message of a talk too: one who sends many short messages
/// in a row has a high one, one who writes a single long message and waits a low one.</param>
/// <param name="LineBreaks">The chance that a message of several sentences puts each on a line of its own.</param>
internal sealed record Voice(
    Language Language, int MinSentences, int MaxSentences, double ShortReplies, double Emoji, bool Lowercase, double Talk,
    double Streak, double LineBreaks);

/// <summary>The made-up people of a generated world. Every name, username and number is invented; the numbers use a
/// country code no country has.</summary>
internal sealed class Cast
{
    private const long FirstPersonId = 1001;

    private static readonly Role[] Roles =
    [
        new("Robin", "Harbor"),
        new("Sam", "Rivers"),
        new("Оксана", "Лісова") { Ukrainian = new("oksana", "Clara", "Woods") },
        new("Mia", "Stone"),
        new("Leo", "Field"),
        new("Nina", "Brooks"),
        new("Андрій", "Вітрович") { Ukrainian = new("andrii", "Adam", "Gale") },
        new("Eva", "North"),
        new("Ігор", "Ясенко") { Ukrainian = new("ihor", "Felix", "Ashby") },
        new("Ivy", "Hill"),
        new("Max", "Reed"),
        new("Zoe", "Lane"),
        new("Tom", "Birch"),
        new("Lily", "Frost"),
        new("Dan", "Shore"),
        new("Ella", "Snow"),
        new("Ben", "Marsh"),
        new("Ada", "Cliff"),
        new("Ray", "Dale"),
        new("Ruth", "Glen"),
        new("Paul", "Wells"),
        new("Iris", "Bay"),
        new("Hugo", "Ash"),
        new("Олена", "Соснова") { Ukrainian = new("olena", "Helen", "Pine") },
        new("Марко", "Гайовий") { Ukrainian = new("marko", "Mark", "Grove") },
        new("Софія", "Річкова") { Ukrainian = new("sofiia", "Sophie", "Ford") },
        new("Дмитро", "Степовий") { Ukrainian = new("dmytro", "Dylan", "Heath") },
        new("Ірина", "Зоряна") { Ukrainian = new("iryna", "Irene", "Dawn") },
        new("Богдан", "Лугович") { Ukrainian = new("bohdan", "Bruno", "Meadow") },
        new("Юлія", "Тиха") { Ukrainian = new("yuliia", "Julia", "Quill") },
        new("Остап", "Боровий") { Ukrainian = new("ostap", "Oscar", "Forrest") },
        new("Леся", "Вишнева") { Ukrainian = new("lesia", "Lucy", "Cherry") },
        new("Назар", "Кремінний") { Ukrainian = new("nazar", "Nathan", "Flint") },
        new("Gwen", "Moor"),
        new("Owen", "Creek"),
    ];

    private Cast(WorldLanguages languages)
    {
        Languages = languages;
        People = [.. Roles.Select((role, index) => PersonAt(role, index))];
    }

    public static Cast Of(WorldLanguages languages) => languages == WorldLanguages.English ? InEnglish : InBoth;

    private static Cast InBoth { get; } = new(WorldLanguages.EnglishAndUkrainian);

    private static Cast InEnglish { get; } = new(WorldLanguages.English);

    public WorldLanguages Languages { get; }

    public Person Owner => People[0];

    /// <summary>The owner first.</summary>
    public IReadOnlyList<Person> People { get; }

    public static Person ForecastBot { get; } = new(2001, "Forecast", "Bot") { Username = "example_forecast_bot", IsBot = true };

    public static Person GifBot { get; } = new(2002, "GIF Finder", string.Empty) { Username = "example_gif_bot", IsBot = true };

    public static IReadOnlyList<StickerPack> StickerPacks { get; } = [new(501, "Happy Animals"), new(502, "Coffee Moods")];

    /// <param name="role">The first name of a person of the world of both languages: whoever plays the part here.</param>
    public Person Played(string role) => People[Array.FindIndex(Roles, known => known.First == role)];

    /// <summary>What a chat planned in <paramref name="language"/> is written in here.</summary>
    public Language Spoken(Language language) => Languages == WorldLanguages.English ? Language.English : language;

    public Voice VoiceOf(Person person)
    {
        var index = (int)(person.Id - FirstPersonId);
        var language = Spoken(Roles[index].Ukrainian is null ? Language.English : Language.Ukrainian);
        return (index % 5) switch
        {
            0 => new Voice(language, 2, 5, 0.10, 0.10, Lowercase: false, Talk: 1.0, Streak: 0.25, LineBreaks: 0.75),
            1 => new Voice(language, 1, 3, 0.35, 0.35, Lowercase: false, Talk: 1.6, Streak: 0.65, LineBreaks: 0.25),
            2 => new Voice(language, 1, 1, 0.45, 0.05, Lowercase: true, Talk: 0.6, Streak: 0.55, LineBreaks: 0),
            3 => new Voice(language, 3, 7, 0.03, 0.15, Lowercase: false, Talk: 0.9, Streak: 0.08, LineBreaks: 0.8),
            _ => new Voice(language, 1, 2, 0.25, 0.60, Lowercase: true, Talk: 0.3, Streak: 0.45, LineBreaks: 0.2),
        };
    }

    // Every second person has a username and every third a phone number, so a source that lists contacts has some.
    private Person PersonAt(Role role, int index)
    {
        var (first, last, username) = role.Ukrainian is not { } ukrainian ? (role.First, role.Last, role.First.ToLowerInvariant())
            : Languages == WorldLanguages.English ? (ukrainian.EnglishFirst, ukrainian.EnglishLast, ukrainian.EnglishFirst.ToLowerInvariant())
            : (role.First, role.Last, ukrainian.Username);
        var id = FirstPersonId + index;
        return new Person(id, first, last)
        {
            Username = index % 2 == 0 ? $"{username}_{id.ToString(CultureInfo.InvariantCulture)}" : null,
            Phone = index % 3 == 0 ? $"+999 555 {id.ToString("D4", CultureInfo.InvariantCulture)}" : null,
        };
    }

    private sealed record Role(string First, string Last)
    {
        /// <summary>Set on whoever writes in Ukrainian.</summary>
        public UkrainianRole? Ukrainian { get; init; }
    }

    /// <param name="Username">The first name in Latin letters.</param>
    /// <param name="EnglishFirst">The first name of whoever plays the part in a world that is all in English.</param>
    /// <param name="EnglishLast">Their last name.</param>
    private sealed record UkrainianRole(string Username, string EnglishFirst, string EnglishLast);
}

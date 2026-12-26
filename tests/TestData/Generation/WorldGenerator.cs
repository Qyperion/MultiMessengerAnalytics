using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>
/// One account's made-up world from a seed: the same seed and size give the same world on any machine and any day.
/// Its private chats differ in character (daily for years with a change of pace, faded, in bursts, calls, voice, media,
/// rare), its three groups have 5, 12 and 30 members who come and go, and there is a bot, the chat with oneself and two
/// channels, one that signs its posts and one that does not. Some people write in Ukrainian, or all in English
/// (<see cref="WorldLanguages"/>). Times run on the people's clock, <see cref="KyivTime"/>,
/// across clock changes, midnight and the small hours.
/// </summary>
public static class WorldGenerator
{
    public const string SmallGroupName = "Book club";
    public const string MiddleGroupName = "Наш будинок";
    public const string LargeGroupName = "Weekend hikers";
    public const string SignedChannelName = "Morning Digest";
    public const string UnsignedChannelName = "City Notes";

    /// <summary>The seed of the world the tests walk and the demo shows.</summary>
    public const int StandardSeed = 2025;

    public static DateTime StartUtc { get; } = new(2022, 1, 10, 6, 0, 0, DateTimeKind.Utc);

    /// <summary>Fixed rather than today: what is measured against the last day of the data comes out the same on any day.</summary>
    public static DateTime EndUtc { get; } = new(2025, 11, 28, 20, 30, 0, DateTimeKind.Utc);

    // These people are the same in a world of either choice of languages.
    private static readonly Cast AnyCast = Cast.Of(WorldLanguages.English);

    public static Person Owner => AnyCast.Owner;

    /// <summary>The partner of the chat of every day for years.</summary>
    public static Person DailyPartner => AnyCast.Played("Sam");

    /// <summary>The partner of the chat that went quiet halfway.</summary>
    public static Person FadedPartner => AnyCast.Played("Mia");

    public static Person Bot => Cast.ForecastBot;

    private static DateOnly FirstDay => DateOnly.FromDateTime(StartUtc);

    private static DateOnly LastDay => DateOnly.FromDateTime(EndUtc);

    public static World Create(int seed, WorldSize size = WorldSize.Small, WorldLanguages languages = WorldLanguages.EnglishAndUkrainian)
    {
        var scale = size == WorldSize.Small ? 1 : 10;
        var cast = Cast.Of(languages);
        Func<Random, Cast, double, Chat>[] plans =
        [
            Daily, DailyInUkrainian, Faded, Bursts, Calls, VoiceNotes, Media, Rare, ForecastBot, Notes,
            GroupPlans.BookClub, GroupPlans.House, GroupPlans.Hikers, ChannelPlans.Digest, ChannelPlans.CityNotes,
        ];

        // Each chat draws from a stream of its own, so a change to one chat's plan leaves the others as they were.
        return new World(cast.Owner, [.. plans.Select((plan, index) => plan(new Random(unchecked((seed * 7919) + index)), cast, scale))]);
    }

    private static Chat Daily(Random random, Cast cast, double scale)
    {
        var partner = DailyPartner;
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.English, Habits.Rich, scale);
        weaver.Talks(FirstDay, LastDay, day => day.Year <= 2023 ? 0.2 : day.Year == 2024 ? 0.08 : 0.16, 3, 12);
        AcrossTheNight(weaver);
        weaver.Days(FirstDay, LastDay, _ => 0.01, start => weaver.Add(weaver.CallBy(weaver.Pick([cast.Owner, partner]), KyivTime.ToUtc(start), CallKind.Voice)));
        weaver.Add(new ChatEvent(partner, KyivTime.ToUtc(new DateTime(2022, 12, 18, 19, 4, 27)), ChatEventKind.ThemeChanged) { Theme = "🎄" });
        weaver.Add(new ChatEvent(cast.Owner, KyivTime.ToUtc(new DateTime(2023, 3, 5, 12, 41, 8)), ChatEventKind.ThemeChanged) { Theme = "🌸" });
        weaver.Add(new ChatEvent(partner, KyivTime.ToUtc(new DateTime(2024, 6, 9, 21, 15, 50)), ChatEventKind.ScreenshotTaken));
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat DailyInUkrainian(Random random, Cast cast, double scale)
    {
        var partner = cast.Played("Оксана");
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.Ukrainian, Habits.Rich, scale);
        var coolingFrom = new DateOnly(2025, 9, 1);
        weaver.Talks(FirstDay, LastDay, day => day < coolingFrom ? 0.15 : 0.04, 3, 10);
        AcrossTheNight(weaver);
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat Faded(Random random, Cast cast, double scale)
    {
        var partner = FadedPartner;
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.English, Habits.Plain, scale);
        var lastTalk = new DateOnly(2023, 6, 30);
        weaver.Talks(FirstDay, lastTalk, _ => 0.2, 3, 10);
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat Bursts(Random random, Cast cast, double scale)
    {
        var partner = cast.Played("Leo");
        DateOnly[] burstStarts = [new(2022, 4, 1), new(2022, 11, 10), new(2023, 7, 1), new(2024, 5, 20), new(2025, 3, 1)];
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.English, Habits.Plain, scale);
        weaver.Talks(FirstDay, LastDay, day => burstStarts.Any(start => day >= start && day < start.AddDays(12)) ? 1.2 : 0.01, 4, 15);
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat Calls(Random random, Cast cast, double scale)
    {
        var partner = cast.Played("Nina");
        Person[] members = [cast.Owner, partner];
        var weaver = new ChatWeaver(random, cast, members, Language.English, Habits.Plain, scale);
        weaver.Talks(FirstDay, LastDay, _ => 0.07, 2, 8);
        weaver.Days(FirstDay, LastDay, _ => 0.05, start =>
            weaver.Add(weaver.CallBy(weaver.Pick(members), KyivTime.ToUtc(start), weaver.Random.NextDouble() < 0.6 ? CallKind.Voice : CallKind.Video)));
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat VoiceNotes(Random random, Cast cast, double scale)
    {
        var partner = cast.Played("Андрій");
        var habits = Habits.Plain with
        {
            Attachments = 0.5,
            AttachmentKinds = [(AttachmentKind.VoiceMessage, 0.7), (AttachmentKind.VideoMessage, 0.3)],
            Captions = 0,
        };
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.Ukrainian, habits, scale);
        weaver.Talks(FirstDay, LastDay, _ => 0.08, 2, 8);
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat Media(Random random, Cast cast, double scale)
    {
        var partner = cast.Played("Eva");
        var habits = Habits.Rich with { Attachments = 0.6, Albums = 0.35 };
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.English, habits, scale);
        weaver.Talks(FirstDay, LastDay, _ => 0.07, 2, 8);
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat Rare(Random random, Cast cast, double scale)
    {
        var partner = cast.Played("Ігор");
        var weaver = new ChatWeaver(random, cast, [cast.Owner, partner], Language.Ukrainian, Habits.Plain, scale);
        weaver.Talks(FirstDay, LastDay, _ => 0.03, 2, 5);
        return weaver.Build(partner.Id, ChatKind.Private, partner.FullName);
    }

    private static Chat ForecastBot(Random random, Cast cast, double scale)
    {
        var bot = Cast.ForecastBot;
        var weaver = new ChatWeaver(random, cast, [cast.Owner, bot], Language.English, Habits.Plain, scale);
        var first = KyivTime.ToUtc(FirstDay.AddDays(3).ToDateTime(new TimeOnly(9, 12, 41)));
        Ask(weaver, cast.Owner, first, "/start", "Hello! Send /forecast to get tomorrow's weather.");
        weaver.Days(FirstDay.AddDays(4), LastDay, _ => 0.04, start => Ask(weaver, cast.Owner, KyivTime.ToUtc(start), "/forecast", weaver.Pick(Phrases.Forecasts)));
        return weaver.Build(bot.Id, ChatKind.Bot, bot.FullName);
    }

    private static void Ask(ChatWeaver weaver, Person owner, DateTime at, string command, string answer)
    {
        weaver.Add(new Message(owner, at, command) { Marks = [new TextMark(MarkKind.BotCommand, 0, command.Length)] });
        weaver.Add(new Message(Cast.ForecastBot, at.AddSeconds(weaver.Random.Next(1, 5)), answer));
    }

    private static Chat Notes(Random random, Cast cast, double scale)
    {
        var habits = new Habits
        {
            Links = 0.3,
            Hashtags = 0.1,
            Forwards = 0.3,
            Edits = 0.05,
            Attachments = 0.2,
            AttachmentKinds = [(AttachmentKind.Photo, 0.6), (AttachmentKind.File, 0.4)],
        };
        var weaver = new ChatWeaver(random, cast, [cast.Owner], Language.English, habits, scale);
        weaver.Talks(FirstDay, LastDay, _ => 0.04, 1, 3);
        foreach (var year in Enumerable.Range(FirstDay.Year, LastDay.Year - FirstDay.Year + 1))
            FormattedNotes(weaver, cast.Owner, KyivTime.ToUtc(new DateTime(year, 8, 14, 21, 7, 33)));

        return weaver.Build(cast.Owner.Id, ChatKind.Self, "Saved Messages");
    }

    private static void FormattedNotes(ChatWeaver weaver, Person owner, DateTime at)
    {
        const string plan = "Plan: run the backup on Sunday";
        const string recipe = "The bread recipe";
        weaver.Add(new Message(owner, at, plan)
        {
            Marks = [new TextMark(MarkKind.Bold, 0, 4), new TextMark(MarkKind.Code, plan.IndexOf("backup", StringComparison.Ordinal), 6)],
        });
        weaver.Add(new Message(owner, at.AddMinutes(2), "Be patient with the dough") { Marks = [new TextMark(MarkKind.Italic, 0, 25)] });
        weaver.Add(new Message(owner, at.AddMinutes(3), recipe)
        {
            Marks = [new TextMark(MarkKind.HiddenLink, 4, recipe.Length - 4) { Url = Phrases.Links[0] }],
        });
    }

    /// <summary>Talks that run across the clock changes of every year, across midnight and across 04:00, where a day
    /// that starts at 04:00 begins.</summary>
    private static void AcrossTheNight(ChatWeaver weaver)
    {
        foreach (var year in Enumerable.Range(FirstDay.Year, LastDay.Year - FirstDay.Year + 1))
        {
            foreach (var shift in Enum.GetValues<ClockShift>())
                weaver.Talk(KyivTime.ShiftDay(year, shift).ToDateTime(new TimeOnly(2, 40, 17)), 24, TimeSpan.FromMinutes(4));

            weaver.Talk(new DateTime(year, 2, 11, 23, 50, 9), 10, TimeSpan.FromMinutes(3));
            weaver.Talk(new DateTime(year, 7, 9, 3, 48, 51), 10, TimeSpan.FromMinutes(3));
        }
    }
}

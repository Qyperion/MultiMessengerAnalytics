using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>The three groups of a generated world: of 5, 12 and 30 members, each with polls, pins, new photos and calls of
/// the whole group, and the two larger ones with people who join by a link, are added, leave and are removed.</summary>
internal static class GroupPlans
{
    private const long BookClubId = 20001;
    private const long HouseId = 20002;
    private const long HikersId = 20003;

    public static Chat BookClub(Random random, Cast cast, double scale)
    {
        var owner = cast.Owner;
        Person[] friends = [cast.Played("Sam"), cast.Played("Mia"), cast.Played("Leo"), cast.Played("Ivy")];
        var weaver = new ChatWeaver(random, cast, [owner, .. friends], Language.English, Habits.Group, scale);
        var story = new GroupStory(weaver, owner, new DateTime(2022, 1, 20, 18, 4, 12), "Books", friends);
        story.Renamed(owner, new DateTime(2022, 3, 1, 20, 15, 40), WorldGenerator.SmallGroupName);
        story.Settle();

        Live(weaver, story, perDay: 0.17, maxTalk: 12, polls: 4, pins: 3, calls: 2);
        return weaver.Build(BookClubId, ChatKind.Group, WorldGenerator.SmallGroupName) with { Roster = story.Roster(friends[0]) };
    }

    public static Chat House(Random random, Cast cast, double scale)
    {
        var owner = cast.Owner;
        var title = cast.Languages == WorldLanguages.English ? "Our building" : WorldGenerator.MiddleGroupName;
        var (olena, marko, dmytro, ostap) = (cast.Played("Олена"), cast.Played("Марко"), cast.Played("Дмитро"), cast.Played("Остап"));
        Person[] neighbours =
        [
            olena, marko, cast.Played("Софія"), dmytro, cast.Played("Ірина"), cast.Played("Богдан"), cast.Played("Юлія"), ostap,
            cast.Played("Леся"), cast.Played("Назар"), cast.Played("Андрій"),
        ];
        var weaver = new ChatWeaver(random, cast, [owner, .. neighbours], Language.Ukrainian, Habits.Group, scale);
        var story = new GroupStory(weaver, olena, new DateTime(2022, 2, 5, 11, 30, 5), title, [owner, .. neighbours[1..5]]);
        story.Added(olena, new DateTime(2022, 6, 10, 19, 2, 44), neighbours[5], neighbours[6]);
        story.JoinedByLink(ostap, new DateTime(2022, 9, 1, 8, 45, 19));
        story.JoinedByLink(neighbours[8], new DateTime(2023, 1, 15, 21, 12, 3));
        story.Added(olena, new DateTime(2023, 5, 5, 17, 40, 58), neighbours[9], neighbours[10]);
        story.Left(dmytro, new DateTime(2024, 3, 1, 22, 5, 31));
        story.Removed(olena, new DateTime(2024, 10, 10, 9, 14, 26), ostap);
        story.Settle();

        Live(weaver, story, perDay: 0.12, maxTalk: 10, polls: 3, pins: 2, calls: 1);
        return weaver.Build(HouseId, ChatKind.Group, title) with { Roster = story.Roster(marko) };
    }

    public static Chat Hikers(Random random, Cast cast, double scale)
    {
        var owner = cast.Owner;
        var people = cast.People.Skip(1).Except(Played("Оксана", "Mia", "Ігор", "Дмитро", "Остап")).ToList();
        var (max, zoe) = (cast.Played("Max"), cast.Played("Zoe"));
        var weaver = new ChatWeaver(random, cast, [owner, .. people], language: null, Habits.Group, scale);
        var story = new GroupStory(weaver, max, new DateTime(2023, 3, 4, 10, 0, 37), "Hiking 2023", [owner, .. Played("Zoe", "Tom", "Lily", "Dan", "Ella", "Ben", "Ada", "Ray")]);
        story.Added(max, new DateTime(2023, 4, 15, 12, 31, 8), Played("Ruth", "Paul", "Iris", "Hugo", "Gwen"));
        Links(story, new DateTime(2023, 5, 20, 19, 0, 0), Played("Owen", "Sam", "Nina", "Eva", "Ivy"));
        story.Renamed(zoe, new DateTime(2024, 1, 1, 12, 0, 45), WorldGenerator.LargeGroupName);
        story.Added(zoe, new DateTime(2024, 2, 10, 18, 22, 14), Played("Олена", "Марко", "Софія", "Ірина", "Богдан"));
        Links(story, new DateTime(2024, 6, 2, 20, 10, 0), Played("Юлія", "Леся", "Назар", "Андрій"));
        story.Added(max, new DateTime(2024, 9, 1, 9, 5, 52), cast.Played("Leo"));
        story.Left(cast.Played("Dan"), new DateTime(2024, 11, 1, 23, 41, 7));
        story.Left(cast.Played("Ray"), new DateTime(2025, 2, 15, 7, 55, 2));
        story.Removed(max, new DateTime(2025, 5, 5, 16, 20, 33), cast.Played("Hugo"));
        story.Settle();

        Live(weaver, story, perDay: 0.15, maxTalk: 14, polls: 5, pins: 3, calls: 4);
        return weaver.Build(HikersId, ChatKind.Group, WorldGenerator.LargeGroupName) with { Roster = story.Roster(zoe) };

        Person[] Played(params string[] roles) => [.. roles.Select(cast.Played)];
    }

    // A few days apart, as people find the link.
    private static void Links(GroupStory story, DateTime firstLocal, Person[] people)
    {
        for (var index = 0; index < people.Length; index++)
            story.JoinedByLink(people[index], firstLocal.AddDays(index * 9).AddMinutes(index * 37));
    }

    private static void Live(ChatWeaver weaver, GroupStory story, double perDay, int maxTalk, int polls, int pins, int calls)
    {
        var firstDay = DateOnly.FromDateTime(story.CreatedUtc);
        var lastDay = DateOnly.FromDateTime(WorldGenerator.EndUtc);
        weaver.Talks(firstDay, lastDay, _ => perDay, 3, maxTalk, weekendLift: 1.5);
        weaver.EveryoneWrites(story.CreatedUtc);

        var span = (WorldGenerator.EndUtc - story.CreatedUtc).TotalDays;
        for (var index = 0; index < polls; index++)
        {
            var at = DayAt(weaver, story, span * (index + 0.5) / polls);
            weaver.Add(weaver.PollBy(AuthorBefore(weaver, story, at), at));
        }

        for (var index = 0; index < pins; index++)
        {
            var at = DayAt(weaver, story, span * (index + 0.7) / pins);
            if (weaver.EarlierMessage(at) is { } pinned)
                weaver.Add(new Pin(story.Creator, at, pinned));
        }

        for (var index = 0; index < calls; index++)
        {
            var at = DayAt(weaver, story, span * (index + 0.3) / calls);
            var length = TimeSpan.FromSeconds(weaver.Random.Next(300, 5400));
            var caller = AuthorBefore(weaver, story, at);
            weaver.Add(new Call(caller, at, CallKind.Group, CallOutcome.Answered, length));
            if (caller != story.Creator)
                weaver.Add(new ChatEvent(caller, at.AddMinutes(-2), ChatEventKind.GroupCallInvite) { Invited = [story.Creator] });
        }

        weaver.Add(new ChatEvent(story.Creator, story.CreatedUtc.AddMinutes(4), ChatEventKind.PhotoChanged));
        weaver.Add(new ChatEvent(story.Creator, story.CreatedUtc.AddDays(span / 2), ChatEventKind.PhotoChanged));
        weaver.Add(new ChatEvent(story.Creator, story.CreatedUtc.AddDays(span / 3), ChatEventKind.TimerChanged) { Timer = TimeSpan.FromDays(7) });
    }

    private static Person AuthorBefore(ChatWeaver weaver, GroupStory story, DateTime at) =>
        weaver.Messages.LastOrDefault(message => message.AtUtc < at)?.Author ?? story.Creator;

    private static DateTime DayAt(ChatWeaver weaver, GroupStory story, double daysIn) =>
        KyivTime.ToUtc(weaver.StartOn(DateOnly.FromDateTime(story.CreatedUtc.AddDays(daysIn))));
}

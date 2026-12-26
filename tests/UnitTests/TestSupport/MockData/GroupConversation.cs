using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class GroupConversation
{
    private const int Seed = 1234;
    private const int ActiveDays = 24;

    private static readonly DateTime Start = new(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);

    private const string LongParagraph =
        "Here is a much longer group message that deliberately crosses the long-message threshold so the " +
        "length distribution and lexical-diversity metrics have something substantial to chew on, with several " +
        "clauses, commas, and ordinary words spread across the whole sentence until it is clearly past two " +
        "hundred characters in total length overall.";

    private static readonly string[] Questions =
        ["are we still on for tonight?", "did everyone see the email?", "what time works for you all?", "can someone call me back?"];

    /// <summary>Mentions, membership events and reactor ids are opt-in to keep default output byte-identical.</summary>
    public static (IReadOnlyList<Message> Messages, List<User> Users) Build(
        int userCount, bool includeServiceMessages = true, bool includeMentions = false,
        bool includeMembershipEvents = false, bool includeReactorIdentities = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(userCount, 2);

        var users = CreateUsers(userCount);
        var rng = new Random(Seed);
        var content = new FixtureContent(rng, Questions, LongParagraph);
        var messages = new List<Message>(userCount * 50);
        int nextId = 1;
        int turn = 0;
        string? lastId = null;

        // ~1.67 messages per user per day, so each participant accrues a meaningful per-user history.
        int burst = Math.Max(userCount, (int)Math.Round(userCount * 5.0 / 3.0, MidpointRounding.ToEven));

        for (int day = 0; day < ActiveDays; day++)
        {
            var now = DayStart(day);

            for (int i = 0; i < burst; i++)
            {
                turn++;

                if (includeServiceMessages && turn % 41 == 0)
                {
                    now = now.AddSeconds(15);
                    messages.Add(TestMessages.Service(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), now));
                    continue;
                }

                int senderIdx = PickSender(turn, day, userCount);
                now = now.AddSeconds(NextGap(rng, i, burst));
                var message = AuthoredMessage(
                    string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), now, turn, users, senderIdx, lastId,
                    content, includeMentions, includeReactorIdentities);
                messages.Add(message);
                lastId = message.MessageId;
            }

            if (day % 4 == 0)
                messages.Add(DayCall(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), day, users));
        }

        if (includeMembershipEvents)
            AddMembershipEvents(messages, users, ref nextId);

        return (messages, users);
    }

    private static List<User> CreateUsers(int userCount) => Enumerable.Range(1, userCount)
        .Select(i => new User
        {
            Id = string.Create(CultureInfo.InvariantCulture, $"g{i}"),
            FirstName = $"User{i}",
            LastName = $"Member{i:00}",
            Username = string.Create(CultureInfo.InvariantCulture, $"user{i}"),
        })
        .ToList();

    private static DateTime DayStart(int day) => Start.AddDays(day * 2 + day % 3).Date.AddHours(7 + day % 12);

    // A recurring day owner forms monologue runs; otherwise authors rotate (7 is coprime to the user counts tested).
    private static int PickSender(int turn, int day, int userCount) => turn % 13 < 3
        ? day % userCount
        : (turn * 7 + day * 3) % userCount;

    // The day's middle message opens a second session; its random gap is still drawn, so later draws keep their place.
    private static int NextGap(Random rng, int i, int burst)
    {
        int gap = 20 + rng.Next(0, 60);
        return i == burst / 2 ? 60 * 60 : gap;
    }

    private static Message AuthoredMessage(
        string id, DateTime now, int turn, IReadOnlyList<User> users, int senderIdx, string? lastId,
        FixtureContent content, bool includeMentions, bool includeReactorIdentities)
    {
        var (text, media, mediaSize) = content.Next();
        if (includeMentions && turn % 9 == 0)
            (text, media, mediaSize) = (WithMention(text, users[(senderIdx + 1) % users.Count]), MediaType.None, 0);

        double? editMinutes = turn % 19 == 0 ? 2 + turn % 5 : null;
        return new Message
        {
            MessageId = id,
            FromId = users[senderIdx].Id,
            Date = now,
            Text = text,
            IsForwarded = turn % 23 == 0,
            Media = new Media { Type = media, Size = mediaSize },
            ReplyToMessageId = lastId is not null && turn % 6 == 0 ? lastId : null,
            EditDate = editMinutes is { } mins ? now.AddMinutes(mins) : null,
            Reactions = turn % 7 == 0 ? PickReactions(content, senderIdx, users, includeReactorIdentities) : [],
        };
    }

    private static string WithMention(string text, User target) => $"@{target.Username} {text}".Trim();

    private static Message DayCall(string id, int day, IReadOnlyList<User> users) => new()
    {
        MessageId = id,
        FromId = users[(day + 1) % users.Count].Id,
        Date = DayStart(day).AddMinutes(90),
        Text = string.Empty,
        Call = new Call
        {
            Type = day % 8 == 0 ? CallType.VideoCall : CallType.AudioCall,
            Duration = day % 12 == 0 ? 0 : 120 + day * 7,
        },
    };

    // Needs ≥ 4 participants for distinct actors and joiners; the joiners keep posting after joining.
    private static void AddMembershipEvents(List<Message> messages, IReadOnlyList<User> users, ref int nextId)
    {
        if (users.Count < 4)
            return;

        string owner = users[0].Id;
        string firstJoiner = users[^1].Id;
        string secondJoiner = users[^2].Id;
        string leaver = users[1].Id;

        messages.Add(TestMessages.Service(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), Start.AddDays(1).AddHours(6),
            new MessageServiceAction { Type = MembershipEventType.TitleChanged, ActorUserId = owner, NewTitle = "Renamed Crew" }));
        messages.Add(TestMessages.Service(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), Start.AddDays(3).AddHours(6),
            new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = [firstJoiner], ActorUserId = owner }));
        messages.Add(TestMessages.Service(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), Start.AddDays(5).AddHours(6),
            new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = [secondJoiner], ActorUserId = owner }));
        messages.Add(TestMessages.Service(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), Start.AddDays(ActiveDays * 2 + 1).AddHours(6),
            new MessageServiceAction { Type = MembershipEventType.Left, AffectedUserIds = [leaver], ActorUserId = leaver }));
    }

    private static List<Reaction> PickReactions(
        FixtureContent content, int senderIdx, IReadOnlyList<User> users, bool includeReactorIdentities)
    {
        var reactions = content.Reactions();

        // Attribution draws no RNG, so enabling identities changes nothing but the reactor ids.
        if (includeReactorIdentities)
            AttributeReactors(reactions, senderIdx, users);
        return reactions;
    }

    // Custom-emoji reactors stay hidden, as premium ones often are, so coverage stays realistically partial.
    private static void AttributeReactors(List<Reaction> reactions, int senderIdx, IReadOnlyList<User> users)
    {
        int n = users.Count;
        foreach (var reaction in reactions)
        {
            if (reaction.IsCustomEmoji)
                continue;

            int attributable = Math.Min(reaction.Count, n - 1);
            var reactorIds = new List<string>(attributable);
            for (int k = 0; k < attributable; k++)
                reactorIds.Add(users[(senderIdx + 1 + k) % n].Id);
            reaction.ReactorUserIds = reactorIds;
        }
    }
}

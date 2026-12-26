using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Worlds;

/// <summary>A world small enough to count by hand: a private chat on two, a second short one, a group of four and a
/// channel. Written line by line, not generated; what the app should show of it is in <see cref="GoldenNumbers"/>.
/// Times are written on the Kyiv clock, where the world's people live.</summary>
public static class GoldenWorld
{
    public const long GroupId = 8302;
    public const long ChannelId = 8303;
    public const string GroupName = "Garden Crew";
    public const string ChannelName = "Harbor Notes";

    /// <summary>Exactly 1,000 characters of "ha" with spaces, a word too short to be anyone's top word.</summary>
    public static string Laughter { get; } = string.Join(' ', Enumerable.Repeat("ha", 333)) + "!!";

    public static Person Owner { get; } = new(7301, "Nora", "Quill");

    public static Person Leo { get; } = new(7302, "Leo", "Marsh");

    public static Person Ivy { get; } = new(7303, "Ivy", "Stone");

    public static Person Theo { get; } = new(7304, "Theo", "Brook");

    /// <summary>Who writes the channel's posts.</summary>
    public static Person Harbor { get; } = new(7305, "Harbor", "Desk");

    public static World Create() => Create(Owner);

    /// <summary>The same chats with <paramref name="owner"/> in place of <see cref="Owner"/>, for an account of its own.</summary>
    public static World Create(Person owner) => new(owner, [LeoChat(owner), IvyChat(owner), Group(owner), Channel(owner)]);

    private static Chat LeoChat(Person nora)
    {
        var leo = Leo;
        var invite = Say(leo, 2024, 3, 4, 19, 0, "Hi Nora, are you free for pancakes this weekend?");
        var firstBatch = Say(nora, 2024, 3, 9, 10, 15, "First batch") with
        {
            Attachment = Photo(),
            Reactions = [Reacted("❤", leo, 2024, 3, 9, 10, 18)],
        };
        var sunday = Say(nora, 2025, 5, 10, 9, 0, "pancakes at my place at noon?");
        var tower = Say(nora, 2025, 5, 10, 12, 30, "pancakes tower") with
        {
            Attachment = Photo(),
            Reactions = [Reacted("😍", leo, 2025, 5, 10, 12, 33)],
        };
        var nextWeek = Say(nora, 2025, 6, 20, 18, 10, "pancakes next week?") with { EditedAtUtc = Kyiv(2025, 6, 20, 18, 12) };

        Entry[] history =
        [
            invite,
            Say(nora, 2024, 3, 4, 19, 4, "Always free for pancakes!") with { Answers = invite },

            // After midnight with nothing else that date: a day of its own only when days start at midnight.
            Say(nora, 2024, 3, 5, 0, 40, "Sleep well"),
            firstBatch,
            Say(leo, 2024, 3, 9, 10, 20, "Looks great") with { Answers = firstBatch },
            Say(leo, 2024, 7, 20, 21, 0, string.Empty) with { Attachment = Voice(TimeSpan.FromSeconds(42)) },
            Say(nora, 2024, 7, 20, 21, 5, "Lovely song, send me the name") with { EditedAtUtc = Kyiv(2024, 7, 20, 21, 6) },
            Say(leo, 2024, 7, 20, 21, 6, "The harbor festival starts on Friday.") with
            {
                Forwarded = new Forward(ChannelName, null, Kyiv(2024, 7, 19, 9, 0)),
            },
            Say(nora, 2024, 7, 20, 21, 8, Laughter),

            // A night on both sides of the day's start at 04:00 and of midnight in UTC (02:00 here in winter).
            Say(nora, 2025, 1, 17, 22, 0, "Still up?"),
            Say(leo, 2025, 1, 17, 22, 10, "Yes, reading about pancakes"),
            Say(nora, 2025, 1, 17, 23, 40, "Same here"),
            Say(leo, 2025, 1, 18, 1, 50, "Time flies"),
            Say(nora, 2025, 1, 18, 2, 10, "Good night then"),
            Say(leo, 2025, 1, 18, 3, 30, "Cannot sleep"),
            Say(nora, 2025, 1, 18, 4, 30, "Me neither, it is morning already"),
            Say(leo, 2025, 1, 18, 11, 0, string.Empty) with { Attachment = new Attachment(AttachmentKind.Sticker) { Sticker = new Sticker("🥞", new StickerPack(4401, "Breakfast")) } },

            // The night the clocks go forward: 02:30 is still winter time, 04:30 already summer time.
            Say(leo, 2025, 3, 29, 20, 0, "Clocks change tonight"),
            Say(nora, 2025, 3, 30, 2, 30, "Do not forget the clocks"),
            Say(leo, 2025, 3, 30, 4, 30, "Done, an hour less of sleep"),

            sunday,
            Say(leo, 2025, 5, 10, 9, 5, "On my way with berries") with { Answers = sunday },
            tower,
            Say(leo, 2025, 5, 10, 12, 40, "Best pancakes ever") with { Reactions = [Reacted("👍", nora, 2025, 5, 10, 12, 41)] },

            new Call(leo, Kyiv(2025, 6, 14, 20, 0), CallKind.Voice, CallOutcome.Answered, new TimeSpan(0, 12, 34)),
            Say(nora, 2025, 6, 14, 20, 15, "Great to hear your voice"),
            Say(leo, 2025, 6, 20, 18, 0, "From the trip") with { Attachment = new Attachment(AttachmentKind.Video) { Length = TimeSpan.FromSeconds(15), FileName = "trip.mp4", MimeType = "video/mp4", SizeBytes = 2_400_000 } },
            nextWeek,
            Say(leo, 2025, 6, 21, 8, 0, "Yes!") with { Answers = nextWeek },
        ];
        return new Chat(leo.Id, ChatKind.Private, leo.FullName, [nora, leo], history);
    }

    private static Chat IvyChat(Person nora)
    {
        var ivy = Ivy;
        var ladder = Say(ivy, 2025, 4, 5, 11, 0, "Can I borrow your ladder?");
        Entry[] history =
        [
            ladder,
            Say(nora, 2025, 4, 5, 11, 20, "Sure, come by after lunch") with { Answers = ladder },
            Say(ivy, 2025, 4, 5, 11, 25, "Great, thank you"),
            Say(ivy, 2025, 4, 5, 15, 0, "Thanks, returning it tomorrow"),
            Say(nora, 2025, 4, 5, 15, 5, "No rush"),
            Say(ivy, 2025, 4, 6, 10, 0, "Ladder is back by your door"),
            Say(nora, 2025, 4, 6, 10, 30, "Got it, thanks"),
            Say(ivy, 2025, 4, 6, 10, 31, "Seedlings for you are on the porch"),
            Say(nora, 2025, 4, 6, 10, 40, "You are the best"),
            Say(ivy, 2025, 4, 6, 10, 41, "Enjoy them"),
        ];
        return new Chat(ivy.Id, ChatKind.Private, ivy.FullName, [nora, ivy], history);
    }

    private static Chat Group(Person nora)
    {
        var (leo, ivy, theo) = (Leo, Ivy, Theo);
        var welcome = Say(nora, 2025, 2, 1, 10, 1, "Welcome to the garden crew");
        var seeds = Say(ivy, 2025, 2, 1, 10, 30, "Who has seeds?");
        var hello = Say(theo, 2025, 2, 3, 12, 5, "Hello everyone");
        var seedlings = Say(ivy, 2025, 2, 8, 9, 0, "Seedlings") with
        {
            Attachment = Photo(),
            Reactions = [new Reaction("🔥", [leo, theo], Kyiv(2025, 2, 8, 9, 15))],
        };
        var water = Say(ivy, 2025, 2, 8, 9, 12, "Every morning I water them");
        var planting = Say(ivy, 2025, 2, 15, 16, 0, "Planting day on Sunday?");

        Entry[] history =
        [
            new GroupEvent(nora, Kyiv(2025, 2, 1, 10, 0), GroupChange.Created) { Members = [leo, ivy], Title = GroupName },
            welcome,
            new Pin(nora, Kyiv(2025, 2, 1, 10, 2), welcome),
            new ChatEvent(ivy, Kyiv(2025, 2, 1, 10, 4), ChatEventKind.PhotoChanged),
            Say(ivy, 2025, 2, 1, 10, 5, "Thanks for the invite") with { Answers = welcome },
            Say(leo, 2025, 2, 1, 10, 7, "Happy to be here"),
            seeds,
            Say(leo, 2025, 2, 1, 10, 32, "I have tomato seeds") with { Answers = seeds },
            new GroupEvent(ivy, Kyiv(2025, 2, 3, 12, 0), GroupChange.Added) { Members = [theo] },
            hello,
            Say(ivy, 2025, 2, 3, 12, 6, "Hi Theo, welcome") with { Answers = hello },
            Say(leo, 2025, 2, 3, 12, 10, "Welcome Theo"),
            seedlings,
            new ChatEvent(ivy, Kyiv(2025, 2, 8, 9, 2), ChatEventKind.PhotoChanged),
            Say(leo, 2025, 2, 8, 9, 10, "They grow fast") with { Answers = seedlings },
            water,
            Say(leo, 2025, 2, 8, 9, 20, "Mine are still tiny") with { Answers = water },
            Say(nora, 2025, 2, 8, 9, 30, "Mine too"),
            planting,
            new Pin(ivy, Kyiv(2025, 2, 15, 16, 1), planting),
            Say(leo, 2025, 2, 15, 16, 2, "Count me in") with { Answers = planting },
            Say(theo, 2025, 2, 15, 16, 5, "Me too") with { Answers = planting },
            Say(ivy, 2025, 2, 15, 16, 10, string.Empty) with { Attachment = Voice(TimeSpan.FromSeconds(20)) },
            Say(nora, 2025, 2, 16, 18, 0, "Great job today, crew"),
            Say(ivy, 2025, 2, 16, 18, 5, "Thank you all"),
        ];
        return new Chat(GroupId, ChatKind.Group, GroupName, [nora, leo, ivy, theo], history)
        {
            Roster =
            [
                new RosterPlace(nora, MemberRank.Creator, null, null),
                new RosterPlace(leo, MemberRank.Member, Kyiv(2025, 2, 1, 10, 0), nora),
                new RosterPlace(ivy, MemberRank.Admin, Kyiv(2025, 2, 1, 10, 0), nora),
                new RosterPlace(theo, MemberRank.Member, Kyiv(2025, 2, 3, 12, 0), ivy),
            ],
        };
    }

    private static Chat Channel(Person nora)
    {
        var desk = Harbor;
        Entry[] history =
        [
            Post(desk, 2025, 1, 10, "The harbor festival starts on Friday.", new PostCounters(1_250, 3, 0)),
            Post(desk, 2025, 2, 14, "Ferry times change in March.", new PostCounters(12_345, 40, 0)),
            Post(desk, 2025, 3, 20, "Spring market this Sunday.", new PostCounters(2_100, 5, 0)),
            Post(desk, 2025, 4, 18, "Lighthouse tours are open again.", new PostCounters(980, 1, 0)),
            Post(desk, 2025, 5, 22, "Sunset over the pier", new PostCounters(3_400, 12, 0)) with { Attachment = Photo() },
        ];
        return new Chat(ChannelId, ChatKind.Channel, ChannelName, [nora, desk], history);
    }

    private static Message Post(Person author, int year, int month, int day, string text, PostCounters counters) =>
        Say(author, year, month, day, 9, 0, text) with { Counters = counters };

    private static Message Say(Person author, int year, int month, int day, int hour, int minute, string text) =>
        new(author, Kyiv(year, month, day, hour, minute), text);

    private static Reaction Reacted(string emoji, Person by, int year, int month, int day, int hour, int minute) =>
        new(emoji, [by], Kyiv(year, month, day, hour, minute));

    private static Attachment Photo() => new(AttachmentKind.Photo) { SizeBytes = 180_000 };

    private static Attachment Voice(TimeSpan length) =>
        new(AttachmentKind.VoiceMessage) { Length = length, MimeType = "audio/ogg", SizeBytes = 64_000, FileName = "voice.ogg" };

    private static DateTime Kyiv(int year, int month, int day, int hour, int minute) =>
        KyivTime.ToUtc(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified));
}

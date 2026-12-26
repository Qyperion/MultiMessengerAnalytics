using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Worlds;

/// <summary>The smallest world worth importing: the owner, one private chat and one group of three, each with a known
/// number of messages.</summary>
public static class TinyWorld
{
    public const int PrivateChatMessages = 24;
    public const int GroupMessages = 36;
    public const long GroupId = 8001;
    public const string GroupName = "Weekend plans";

    private static readonly string[] Lines =
    [
        "Good morning!",
        "Are we still on for Saturday?",
        "Yes, see you at ten.",
        "I will bring the map.",
        "The forecast looks fine.",
        "Running five minutes late.",
        "No problem, take your time.",
        "Shall we take the train?",
        "The early one leaves at nine.",
        "Sounds good to me.",
        "Do not forget the tickets.",
        "Already in my bag.",
    ];

    public static Person Owner { get; } = new(7001, "Alex", "Tester");

    public static Person Partner { get; } = new(7002, "Sam", "Rivers");

    public static Person Member { get; } = new(7003, "Kim", "Lake");

    public static World Create() => Create(Owner);

    /// <summary>The same chats with <paramref name="owner"/> in place of <see cref="Owner"/>, for an account of its own.</summary>
    public static World Create(Person owner) => new(owner, [PrivateChat(owner), Group(owner)]);

    private static Chat PrivateChat(Person owner)
    {
        Person[] members = [owner, Partner];
        return new Chat(
            Partner.Id, ChatKind.Private, Partner.FullName, members,
            Conversation(members, PrivateChatMessages, new DateTime(2025, 3, 3, 8, 0, 0, DateTimeKind.Utc), perDay: 8, gap: TimeSpan.FromMinutes(37)));
    }

    private static Chat Group(Person owner)
    {
        Person[] members = [owner, Partner, Member];
        return new Chat(
            GroupId, ChatKind.Group, GroupName, members,
            Conversation(members, GroupMessages, new DateTime(2025, 3, 10, 17, 0, 0, DateTimeKind.Utc), perDay: 9, gap: TimeSpan.FromMinutes(23)));
    }

    /// <summary>The members write in turn, <paramref name="perDay"/> messages a day from the same hour.</summary>
    private static Entry[] Conversation(Person[] members, int count, DateTime firstUtc, int perDay, TimeSpan gap) =>
        [.. Enumerable.Range(0, count).Select(index => new Message(
            members[index % members.Length],
            firstUtc.AddDays(index / perDay) + (gap * (index % perDay)),
            Lines[index % Lines.Length]))];
}

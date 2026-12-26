using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;

namespace MultiMessengerAnalytics.TestData.Worlds;

/// <param name="Name">What is odd about the chat.</param>
/// <param name="IsPassedOver">The app leaves such a chat out of an import.</param>
public sealed record EdgeCase(string Name, Chat Chat, bool IsPassedOver = false)
{
    public override string ToString() => Name;
}

/// <summary>The chats rendering tends to break on, each as small as it can be and named for what is odd about it.
/// Written by hand, not generated.</summary>
public static class EdgeCases
{
    /// <summary>One more than the largest group the app analyzes.</summary>
    public const int MembersOverTheLimit = 101;

    private const int MaxGroupMembers = MembersOverTheLimit - 1;
    private const int LongestMessage = 4096;

    private static readonly DateTime Start = new(2024, 4, 2, 9, 15, 23, DateTimeKind.Utc);
    private static readonly string[] Lines =
    [
        "Hello, how are you?", "All good here, thanks.", "Shall we meet tomorrow?", "Yes, at noon.", "See you then.",
        "The weather turned cold.", "I will bring a jacket.",
    ];

    public static Person Owner { get; } = new(9000, "Jordan", "Quill") { Username = "jordan_9000" };

    public static IReadOnlyList<EdgeCase> All { get; } = Of(Owner);

    /// <summary>Every edge case with <paramref name="owner"/> in place of <see cref="Owner"/>, for a world of another
    /// account.</summary>
    public static IReadOnlyList<EdgeCase> Of(Person owner) =>
    [
        new("One message", Private(owner, 9001, "Quinn", "Ember", partner => [Said(partner, 0, "Hello, is this the right number?")])),
        new("Group where one wrote", GroupWhereOneWrote(owner)),
        new("Attachments only", Private(owner, 9003, "Rowan", "Pike", partner => AttachmentsOnly(owner, partner))),
        new("Calls only", Private(owner, 9004, "Sky", "Vale", partner => CallsOnly(owner, partner))),
        new("Emoji only", Private(owner, 9005, "Jules", "Fern", partner => EmojiOnly(owner, partner))),
        new("One long message", Private(owner, 9006, "Kai", "Moss", partner => OneLongMessage(owner, partner))),
        new("All in one day", Private(owner, 9007, "Remy", "Oak", partner => Turns(owner, partner, 40, TimeSpan.FromMinutes(17)))),
        new("Only the partner wrote", Private(owner, 9008, "Noel", "Reef", partner => [.. Enumerable.Range(0, 25).Select(index => Said(partner, index * 1440 + 3, Lines[index % Lines.Length]))])),
        new("Nameless member", NamelessMember(owner)),
        new("Emoji and right-to-left names", EmojiAndRightToLeftNames(owner)),
        new("Group at the member limit", NumberedGroup(owner, 9104, "Hundred", MaxGroupMembers, firstPersonId: 9200)),
        new("Group over the member limit", NumberedGroup(owner, 9105, "Hundred and one", MembersOverTheLimit, firstPersonId: 9300), IsPassedOver: true),
        new("Open group", Community(owner)),
        new("Group the owner left", LeftGroup(owner), IsPassedOver: true),
    ];

    /// <summary>The edge case named so, with <paramref name="owner"/> in place of <see cref="Owner"/>.</summary>
    public static Chat ChatOf(string name, Person owner) => Of(owner).Single(edge => edge.Name == name).Chat;

    /// <summary>Every edge case the app imports, in one account.</summary>
    public static World World() => new(Owner, [.. All.Where(edge => !edge.IsPassedOver).Select(edge => edge.Chat)]);

    /// <summary>Every edge case the app passes over, with one ordinary chat: an import of nothing else is turned down.</summary>
    public static World PassedOver() =>
        new(Owner, [Private(Owner, 9010, "Ari", "Brook", partner => Turns(Owner, partner, 6, TimeSpan.FromHours(5))), .. All.Where(edge => edge.IsPassedOver).Select(edge => edge.Chat)]);

    public static World WorldOf(EdgeCase edge) => new(Owner, [edge.Chat]);

    private static Chat Private(Person owner, long partnerId, string firstName, string lastName, Func<Person, Entry[]> history)
    {
        var partner = new Person(partnerId, firstName, lastName);
        return new Chat(partner.Id, ChatKind.Private, partner.FullName, [owner, partner], history(partner));
    }

    private static Message Said(Person author, int minutes, string text) => new(author, Start.AddMinutes(minutes).AddSeconds(minutes % 47), text);

    private static Entry[] Turns(Person owner, Person partner, int count, TimeSpan gap) =>
        [.. Enumerable.Range(0, count).Select(index => new Message(index % 2 == 0 ? owner : partner, Start + (gap * index), Lines[index % Lines.Length]))];

    private static Entry[] AttachmentsOnly(Person owner, Person partner)
    {
        Attachment[] attachments =
        [
            new(AttachmentKind.Photo) { SizeBytes = 180_000 },
            new(AttachmentKind.VoiceMessage) { SizeBytes = 40_000, Length = TimeSpan.FromSeconds(12), MimeType = "audio/ogg" },
            new(AttachmentKind.Sticker) { SizeBytes = 20_000, MimeType = "image/webp", Sticker = new Sticker("😺", new StickerPack(601, "Cats")) },
            new(AttachmentKind.VideoMessage) { SizeBytes = 900_000, Length = TimeSpan.FromSeconds(9), MimeType = "video/mp4" },
            new(AttachmentKind.File) { SizeBytes = 64_000, FileName = "list.pdf", MimeType = "application/pdf" },
            new(AttachmentKind.Animation) { SizeBytes = 300_000, Length = TimeSpan.FromSeconds(3), FileName = "loop.mp4", MimeType = "video/mp4" },
        ];
        return [.. Enumerable.Range(0, 12).Select(index => new Message(index % 3 == 0 ? owner : partner, Start.AddHours(index * 7), string.Empty) { Attachment = attachments[index % attachments.Length] })];
    }

    private static Entry[] CallsOnly(Person owner, Person partner)
    {
        (CallKind Kind, CallOutcome Outcome, int Seconds)[] calls =
        [
            (CallKind.Voice, CallOutcome.Answered, 340), (CallKind.Video, CallOutcome.Missed, 0), (CallKind.Voice, CallOutcome.Declined, 0),
            (CallKind.Video, CallOutcome.Answered, 1260), (CallKind.Voice, CallOutcome.Dropped, 45), (CallKind.Voice, CallOutcome.Answered, 75),
            (CallKind.Voice, CallOutcome.Missed, 0), (CallKind.Video, CallOutcome.Answered, 610),
        ];
        return [.. calls.Select((call, index) => new Call(index % 2 == 0 ? owner : partner, Start.AddDays(index * 3).AddMinutes(index * 41), call.Kind, call.Outcome, TimeSpan.FromSeconds(call.Seconds)))];
    }

    private static Entry[] EmojiOnly(Person owner, Person partner)
    {
        string[] texts = ["😂😂", "👍", "❤️🔥", "🙏", "😮😮😮", "🎉", "🤔", "😴", "☕☕", "🌧"];
        return [.. Enumerable.Range(0, 20).Select(index => new Message(index % 2 == 0 ? owner : partner, Start.AddMinutes(index * 9).AddSeconds(index), texts[index % texts.Length]))];
    }

    private static Entry[] OneLongMessage(Person owner, Person partner)
    {
        var words = string.Join(' ', Enumerable.Repeat(string.Join(' ', Lines), 200));
        return
        [
            Said(owner, 0, "Can you send me the whole story?"),
            Said(partner, 4, words[..LongestMessage]),
            Said(owner, 31, "Thanks, that is a lot to read."),
        ];
    }

    private static Chat GroupWhereOneWrote(Person owner)
    {
        var speaker = new Person(9021, "Ivo", "Lark");
        Person[] members = [owner, speaker, new(9022, "Uma", "Rush"), new(9023, "Teo", "Glade")];
        return new Chat(9101, ChatKind.Group, "Quiet group", members, [.. Enumerable.Range(0, 6).Select(index => Said(speaker, index * 95, Lines[index]))]);
    }

    private static Chat NamelessMember(Person owner)
    {
        var nameless = new Person(9031, string.Empty, string.Empty);
        Person[] members = [owner, new(9032, "Pia", "Dune"), new(9033, "Ezra", "Holt"), nameless];
        return new Chat(9102, ChatKind.Group, "Old friends", members, [.. Enumerable.Range(0, 16).Select(index => Said(members[index % members.Length], index * 23, Lines[index % Lines.Length]))]);
    }

    private static Chat EmojiAndRightToLeftNames(Person owner)
    {
        Person[] members =
        [
            owner, new(9041, "Sunny ☀️", "Day 🌻"), new(9042, "ليلى", "النجمة"), new(9043, "טל", "ים"), new(9044, "🦊", string.Empty),
        ];
        return new Chat(9103, ChatKind.Group, "🌍 Friends · أصدقاء", members, [.. Enumerable.Range(0, 20).Select(index => Said(members[index % members.Length], index * 13, Lines[index % Lines.Length]))]);
    }

    private static Chat NumberedGroup(Person owner, long id, string name, int size, long firstPersonId)
    {
        Person[] members = [owner, .. Enumerable.Range(1, size - 1).Select(number => new Person(firstPersonId + number, "Member", number.ToString("D2", CultureInfo.InvariantCulture)))];
        return new Chat(id, ChatKind.Group, name, members, [.. members.Select((member, index) => Said(member, index * 11, Lines[index % Lines.Length]))]);
    }

    private static Chat Community(Person owner)
    {
        Person[] members = [owner, new(9051, "Lou", "Cove"), new(9052, "Ren", "Spire")];
        return new Chat(9106, ChatKind.Community, "Open city forum", members, [.. Enumerable.Range(0, 8).Select(index => Said(members[index % members.Length], index * 30, Lines[index % Lines.Length]))]);
    }

    private static Chat LeftGroup(Person owner)
    {
        Person[] members = [owner, new(9061, "Bea", "Knoll"), new(9062, "Gil", "Ford")];
        return new Chat(9107, ChatKind.Group, "Former team", members, [.. Enumerable.Range(0, 8).Select(index => Said(members[index % members.Length], index * 60, Lines[index % Lines.Length]))])
        {
            OwnerHasLeft = true,
        };
    }
}

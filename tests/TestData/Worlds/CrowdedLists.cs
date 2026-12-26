using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;

namespace MultiMessengerAnalytics.TestData.Worlds;

/// <summary>An account with more chats of each kind than a list shows on its first page, each chat a few lines long:
/// for the lists' search, sorting and paging rather than for statistics.</summary>
public static class CrowdedLists
{
    /// <summary>Two more than a list's page holds.</summary>
    public const int ChatsOfEachKind = 12;

    private static readonly DateTime Start = new(2024, 9, 2, 8, 0, 0, DateTimeKind.Utc);

    private static readonly string[] FirstNames =
        ["Arlo", "Bree", "Cyra", "Dax", "Esme", "Finn", "Gaia", "Hale", "Inez", "Jett", "Kira", "Lyle"];

    private static readonly string[] Lines = ["Morning!", "How did it go?", "Fine, thanks.", "Talk later."];

    public static Person Owner { get; } = new(8000, "Casey", "Morrow");

    public static World Create() =>
        new(Owner, [.. Enumerable.Range(0, ChatsOfEachKind).SelectMany(index => new[] { Private(index), Bot(index), Group(index), Channel(index) })]);

    /// <summary>The partner of the <paramref name="index"/>th private chat, its index from 0.</summary>
    public static string PartnerName(int index) => $"{FirstNames[index]} Lane";

    /// <summary>Each private chat holds one message more than the one before, so sorting by count reorders them.</summary>
    private static Chat Private(int index)
    {
        var partner = new Person(8100 + index, FirstNames[index], "Lane");
        return new Chat(partner.Id, ChatKind.Private, partner.FullName, [Owner, partner], Talk([Owner, partner], index, index + 2));
    }

    private static Chat Bot(int index)
    {
        var bot = new Person(8200 + index, $"Helper {Number(index)}", string.Empty)
        {
            IsBot = true,
            Username = $"helper{Number(index)}_bot",
        };
        return new Chat(bot.Id, ChatKind.Bot, bot.FullName, [Owner, bot], Talk([Owner, bot], index, 2));
    }

    private static Chat Group(int index)
    {
        Person[] members = [Owner, new(8300 + (index * 2), "Noor", Number(index)), new(8301 + (index * 2), "Pax", Number(index))];
        return new Chat(8500 + index, ChatKind.Group, $"Circle {Number(index)}", members, Talk(members, index, 4));
    }

    private static Chat Channel(int index)
    {
        var author = new Person(8600 + index, "Quill", Number(index));
        return new Chat(8700 + index, ChatKind.Channel, $"Bulletin {Number(index)}", [Owner, author], Talk([author], index, 2));
    }

    private static Entry[] Talk(Person[] people, int index, int count) =>
    [
        .. Enumerable.Range(0, count).Select(turn =>
            new Message(people[turn % people.Length], Start.AddDays(index).AddMinutes(turn * 7), Lines[turn % Lines.Length])),
    ];

    private static string Number(int index) => (index + 1).ToString("D2", CultureInfo.InvariantCulture);
}

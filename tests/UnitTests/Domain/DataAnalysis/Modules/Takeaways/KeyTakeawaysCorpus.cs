using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Takeaways;

/// <summary>Every corpus sits just past the card floors (200 messages, 30 days) unless the floor itself is under test.</summary>
internal static class KeyTakeawaysCorpus
{
    private const string Text = "a short ordinary sentence";

    // A Monday, so weekday expectations read off the calendar.
    public static readonly DateTime Start = new(2024, 1, 1, 12, 0, 0);

    public static readonly TimeSpan FourHours = TimeSpan.FromHours(4);

    public static readonly List<User> TwoUsers =
    [
        new() { Id = "a", FirstName = "Alice" },
        new() { Id = "b", FirstName = "Bob" },
    ];

    public static List<Message> Run(DateTime start, TimeSpan step, params (string FromId, int Count)[] runs)
    {
        var messages = new List<Message>();
        var date = start;

        foreach (var (fromId, count) in runs)
        {
            for (int i = 0; i < count; i++)
            {
                var id = string.Create(CultureInfo.InvariantCulture, $"{start:yyyyMMddHHmm}-{messages.Count}");
                messages.Add(Message(id, fromId, date));
                date += step;
            }
        }

        return messages;
    }

    public static Message Message(string id, string fromId, DateTime date) => new()
    {
        MessageId = id,
        FromId = fromId,
        Date = date,
        Text = Text,
    };
}

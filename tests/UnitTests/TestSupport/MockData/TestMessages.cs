using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class TestMessages
{
    public static Message Text(
        string id, string from, DateTime date, string text = "hello", string? replyTo = null, List<Reaction>? reactions = null) => new()
        {
            MessageId = id,
            FromId = from,
            Date = date,
            Text = text,
            ReplyToMessageId = replyTo,
            Reactions = reactions ?? [],
        };

    public static Message Service(string id, DateTime date, MessageServiceAction? action = null) => new()
    {
        MessageId = id,
        Date = date,
        Text = string.Empty,
        ServiceAction = action,
    };

    /// <summary>Ids "0", "1", … a minute apart, with no author.</summary>
    public static List<Message> Texts(params string[] texts) => texts
        .Select((text, index) => new Message
        {
            MessageId = index.ToString(CultureInfo.InvariantCulture),
            Text = text,
            Date = new DateTime(2024, 1, 1).AddMinutes(index),
        })
        .ToList();

    public static Message Unattributed(string? text, bool isForwarded = false, string? id = null) => new()
    {
        MessageId = id ?? Guid.NewGuid().ToString(),
        Date = new DateTime(2024, 1, 1, 10, 0, 0),
        Text = text,
        IsForwarded = isForwarded,
    };
}

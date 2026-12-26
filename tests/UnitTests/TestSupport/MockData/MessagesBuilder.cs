using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal sealed class MessagesBuilder
{
    private MessagesBuilder(IReadOnlyCollection<Message> messages)
    {
        Messages = messages;
    }

    private const string FirstAuthorId = "1";
    private const string SecondAuthorId = "2";

    private static readonly DateTime TextMessageDate = new(2024, 1, 1, 12, 0, 0);

    private IReadOnlyCollection<Message> Messages { get; }

    public static Message CreateMessageFromText(string text)
    {
        return new Message
        {
            Text = text,
            Date = TextMessageDate,
        };
    }

    public static List<User> Authors() =>
    [
        new() { FirstName = "Aaa", LastName = "Bbb", Id = FirstAuthorId },
        new() { FirstName = "Ddd", LastName = "Ccc", Id = SecondAuthorId },
    ];

    public static MessagesBuilder GenerateDialog(int messagesCount)
    {
        var random = new Random(messagesCount);
        var fromId = FirstAuthorId;
        var toId = SecondAuthorId;

        var mediaValues = Enum.GetValues<MediaType>();
        long defaultTimeOffset = 0;

        var messages = Enumerable.Range(0, messagesCount).Select((_, i) =>
        {
            var messageFromId = random.Next() % 2 == 0 ? fromId : toId;
            var textLength = random.Next(0, 400);
            var isForwarder = random.Next(0, 200) == 1;
            var withMedia = random.Next(0, 10) == 1;
            var randomMediaType = withMedia
                ? (MediaType)mediaValues.GetValue(random.Next(mediaValues.Length))!
                : MediaType.None;

            defaultTimeOffset += random.Next(3, 604800);

            return new Message
            {
                FromId = messageFromId,
                Text = CreateRandomString(random, textLength),
                IsForwarded = isForwarder,
                Media = new Media { Type = randomMediaType, Size = withMedia ? random.Next(1, 2000) : 0 },
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = ConstructDateFromUnixEpoch(defaultTimeOffset),
            };
        }).ToList();
        var builder = new MessagesBuilder(messages);

        return builder;
    }

    public MessagesBuilder WithForwarded()
    {
        foreach (var message in Messages)
        {
            message.IsForwarded = true;
        }

        return this;
    }

    public MessagesBuilder WithNullText()
    {
        foreach (var message in Messages)
        {
            message.Text = null;
        }

        return this;
    }

    public MessagesBuilder WithEmptyText()
    {
        foreach (var message in Messages)
        {
            message.Text = string.Empty;
        }

        return this;
    }

    public IReadOnlyCollection<Message> Build() => Messages;

    private static string CreateRandomString(Random random, int stringLength)
    {
        var stringBuilder = new StringBuilder();

        var remainingLength = stringLength;
        while (remainingLength > 0)
        {
            var wordLength = random.Next(3, 14);
            var word = GetRandomWord(random, wordLength);

            stringBuilder.Append(word);
            stringBuilder.Append(' ');

            remainingLength -= wordLength + 1;
        }

        return new string(stringBuilder.ToString().Take(stringLength).ToArray());
    }

    private static string GetRandomWord(Random random, int wordLength)
    {
        const string allowedChars = "ABCDEFGHJKLMNOPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz0123456789!@$?_-";
        char[] chars = new char[wordLength];
        for (int i = 0; i < wordLength; i++)
        {
            chars[i] = allowedChars[random.Next(0, allowedChars.Length)];
        }

        return new string(chars);
    }

    private static DateTime ConstructDateFromUnixEpoch(long secondsFromUnixStart)
    {
        return new DateTime(year: 1970, month: 1, day: 1, hour: 0, minute: 0, second: 0, millisecond: 0).AddSeconds(secondsFromUnixStart);
    }
}

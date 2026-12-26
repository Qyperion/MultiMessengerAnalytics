using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Benchmarks.Infrastructure;

/// <summary>Mirrors what <c>UserMessagesStep</c> appends: pages walked newest-first (the worst case for the final
/// ordering), each page's tail repeated at the head of the next, the overlap the dedupe exists for.</summary>
public static class SyntheticDialogFactory
{
    public const int TypicalDialogSize = 22_000;
    public const int LargeDialogSize = 100_000;

    // Not UTC: an identity conversion would understate the per-message mapping cost.
    public static readonly ZoneTimeline Zones = new(
        TimeZoneInfo.CreateCustomTimeZone("Benchmark/+02", TimeSpan.FromHours(2), "Benchmark +02", "Benchmark +02"));

    // ~2% of a 100-message page, matching the duplicate rate the boundary overlap produces in practice.
    private const int OverlapPerChunk = 2;

    private const int Seed = 20260723;

    private static readonly string[] ParticipantIds = ["1000000001", "1000000002"];

    private static readonly string[] Words =
    [
        "привіт", "як", "справи", "сьогодні", "завтра", "добре", "ок", "думаю", "що", "це",
        "буде", "цікаво", "подивимось", "дякую", "звісно", "не", "знаю", "давай", "потім",
        "зустрінемось", "ввечері", "працює", "перевірив", "готово"
    ];

    public static IReadOnlyList<MessageChunk> CreateChunks(int messageCount)
    {
        var messages = CreateMessages(messageCount);
        var chunkSize = DialogLoadingWorkflow.MessageChunkSize;
        var chunks = new List<MessageChunk>((messageCount / chunkSize) + 1);

        for (var offset = 0; offset < messageCount; offset += chunkSize)
        {
            var page = new List<DtoMessage>(chunkSize + OverlapPerChunk);

            for (var back = Math.Min(offset, OverlapPerChunk); back > 0; back--)
                page.Add(ShallowCopy(messages[offset - back]));

            var end = Math.Min(offset + chunkSize, messageCount);
            for (var i = offset; i < end; i++)
                page.Add(messages[i]);

            chunks.Add(new MessageChunk(page));
        }

        return chunks;
    }

    private static List<DtoMessage> CreateMessages(int messageCount)
    {
        var random = new Random(Seed);
        var messages = new List<DtoMessage>(messageCount);
        var timestamp = new DateTime(2025, 6, 1, 21, 30, 0, DateTimeKind.Utc);

        for (var i = 0; i < messageCount; i++)
        {
            messages.Add(CreateMessage(messageCount - i, timestamp, random));
            timestamp = timestamp.AddSeconds(-random.Next(20, 600));
        }

        return messages;
    }

    private static DtoMessage CreateMessage(int id, DateTime date, Random random)
    {
        var roll = random.Next(100);
        var isMedia = roll < 10;

        return new DtoMessage
        {
            MessageId = id.ToString(CultureInfo.InvariantCulture),
            FromId = ParticipantIds[random.Next(ParticipantIds.Length)],
            Date = date,
            Text = roll < 12 ? null : CreateText(random),
            Media = isMedia
                ? new DtoMedia { Type = DtoMediaType.Photo, Size = random.Next(50_000, 4_000_000) }
                : new DtoMedia(),
            Call = new DtoCall(),
            ReplyToMessageId = roll >= 80
                ? Math.Max(1, id - random.Next(1, 20)).ToString(CultureInfo.InvariantCulture)
                : null,
            EditDate = roll is >= 30 and < 35 ? date.AddMinutes(2) : null,
            Reactions = roll >= 85
                ? [new DtoReaction { Emoji = "👍", Count = random.Next(1, 4), ReactorUserIds = [ParticipantIds[0]] }]
                : [],
            Entities = roll is >= 60 and < 68
                ? [new DtoTextEntity { Type = DtoTextEntityType.Url, Offset = 0, Length = 8, Url = "https://example.invalid/a" }]
                : [],
        };
    }

    private static string CreateText(Random random)
    {
        var wordCount = random.Next(1, 15);
        var words = new string[wordCount];
        for (var i = 0; i < wordCount; i++)
            words[i] = Words[random.Next(Words.Length)];

        return string.Join(' ', words);
    }

    // A real boundary duplicate is a second deserialized object, so it must not be the same instance.
    private static DtoMessage ShallowCopy(DtoMessage message) => new()
    {
        MessageId = message.MessageId,
        FromId = message.FromId,
        Date = message.Date,
        Text = message.Text,
        Media = message.Media,
        Call = message.Call,
        ReplyToMessageId = message.ReplyToMessageId,
        EditDate = message.EditDate,
        Reactions = message.Reactions,
        Entities = message.Entities,
    };
}

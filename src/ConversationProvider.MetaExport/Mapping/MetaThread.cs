using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

internal sealed record ThreadMessage(RawMessage Raw, string SenderName, long TimestampMs);

/// <summary>A chat's files put together: the messages oldest first, those without an author or a time left out.</summary>
internal sealed class MetaThread
{
    public MetaThread(string box, string folder, IReadOnlyList<ThreadPart> parts)
    {
        if (parts.Count == 0)
            throw new ArgumentException("A chat has at least one file.", nameof(parts));

        Box = box;
        Folder = folder;

        var first = parts.OrderBy(part => part.Number).First();
        Title = first.Title;
        Participants = first.Participants;
        IsJoinable = parts.Any(part => part.IsJoinable);

        // The first file holds the newest messages, and each file lists them newest first.
        var messages = new List<ThreadMessage>();
        foreach (var part in parts.OrderByDescending(part => part.Number))
        {
            for (var index = part.NewestFirst.Count - 1; index >= 0; index--)
            {
                var message = part.NewestFirst[index];
                if (message is { TimestampMs: { } timestampMs, SenderName: { Length: > 0 } senderName })
                    messages.Add(new ThreadMessage(message, senderName, timestampMs));
            }
        }

        OldestFirst = MetaTimeOrder.OldestFirst(messages, message => message.TimestampMs);
    }

    public string Box { get; }

    public string Folder { get; }

    public string Title { get; }

    /// <summary>By display name, as listed; an account that is gone carries a placeholder name, the same for all.</summary>
    public IReadOnlyList<string> Participants { get; }

    /// <summary>A group: one can be invited to it by link, which a chat with one person never offers.</summary>
    public bool IsJoinable { get; }

    /// <summary>A message without an author or a time is left out.</summary>
    public IReadOnlyList<ThreadMessage> OldestFirst { get; }
}

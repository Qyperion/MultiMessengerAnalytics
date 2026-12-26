namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>Who a chat handed to the corpus is with, as an import's summary counts it.</summary>
public enum ExportChatShape
{
    WithOnePerson,
    WithBot,
    WithSelf,
    Group,
    Channel,
}

/// <summary>The chats and rows a reader hands to the corpus, counted as it goes, and its progress told from them: at
/// whatever the reader reports, at every <see cref="ExportReadProgress.MessagesPerReport"/>-th row and, where it asks,
/// once <see cref="ExportReadProgress.BytesPerReport"/> bytes more are read.</summary>
/// <param name="bytesRead">How far into the file the reader is.</param>
public sealed class ExportReadTally(IProgress<ExportReadProgress>? progress, Func<long> bytesRead)
{
    private int _privateChats;
    private int _botChats;
    private bool _hasChatWithSelf;
    private int _groups;
    private int _channels;
    private long _messages;
    private DateTime? _latestMessageDate;
    private long _reportedBytes;

    /// <summary>The chat progress names; null between chats.</summary>
    public string? ChatName { get; set; }

    private int Conversations => _privateChats + _botChats + (_hasChatWithSelf ? 1 : 0) + _groups + _channels;

    public void Count(ExportChatShape shape) => Add(shape, 1);

    /// <summary>Takes back a chat <see cref="Count"/> counted, with the <paramref name="rows"/> of it already handed to
    /// the corpus: the reader passed it over after all.</summary>
    public void PassOver(ExportChatShape shape, long rows)
    {
        Add(shape, -1);
        _messages -= rows;
    }

    private void Add(ExportChatShape shape, int chats)
    {
        switch (shape)
        {
            case ExportChatShape.WithOnePerson: _privateChats += chats; break;
            case ExportChatShape.WithBot: _botChats += chats; break;
            case ExportChatShape.WithSelf: _hasChatWithSelf = chats > 0; break;
            case ExportChatShape.Group: _groups += chats; break;
            case ExportChatShape.Channel: _channels += chats; break;
            default: throw new ArgumentOutOfRangeException(nameof(shape), shape, "Unknown shape of a chat.");
        }
    }

    /// <summary><see cref="Count"/>, then a report that names the chat.</summary>
    public void Begin(ExportChatShape shape, string? chatName)
    {
        Count(shape);
        ChatName = chatName;
        Report();
    }

    /// <summary>A row handed to the corpus, whoever's it is.</summary>
    public void Message()
    {
        if (++_messages % ExportReadProgress.MessagesPerReport == 0)
            Report();
    }

    public void NoteLastMessage(DateTime? date)
    {
        if (date is { } last && (_latestMessageDate is not { } latest || last > latest))
            _latestMessageDate = last;
    }

    /// <summary><see cref="NoteLastMessage"/>, then a report between chats.</summary>
    public void End(DateTime? lastMessageDate)
    {
        NoteLastMessage(lastMessageDate);
        ChatName = null;
        Report();
    }

    public void ReportIfFarRead()
    {
        if (bytesRead() - _reportedBytes >= ExportReadProgress.BytesPerReport)
            Report();
    }

    public void Report()
    {
        _reportedBytes = bytesRead();
        progress?.Report(new ExportReadProgress(_reportedBytes, Conversations, _messages, ChatName));
    }

    /// <param name="rest">What the reader tells besides the chats and rows it handed over.</param>
    public ExportSummary Summarize(ExportSummary rest) => rest with
    {
        PrivateChats = _privateChats,
        BotChats = _botChats,
        HasSavedMessages = _hasChatWithSelf,
        Groups = _groups,
        Channels = _channels,
        Messages = _messages,
        LatestMessageDate = _latestMessageDate,
    };
}

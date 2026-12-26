using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

/// <summary>What one source writes for one thing in one language: known words, known to write nothing, or not
/// known — nothing is put in by translating.</summary>
internal sealed class Words
{
    private readonly string[]? _items;

    private Words(string[]? items) => _items = items;

    public static Words Unknown { get; } = new(null);

    /// <summary>The source never writes such a line, whatever its language.</summary>
    public static Words NotWritten { get; } = new([]);

    public IReadOnlyList<string> Items => _items ?? [];

    public static Words Of(params string[] items)
    {
        if (items.Length == 0)
            throw new ArgumentException("Known words are at least one; a source writing none is NotWritten.", nameof(items));

        return new Words(items);
    }
}

/// <summary>The words of one thing in one language as each source writes them: Android, WhatsApp Web and iPhone
/// differ even in one language.</summary>
internal sealed record SourceWords(Words Android, Words Web, Words IPhone)
{
    public static SourceWords Unknown { get; } = new(Words.Unknown, Words.Unknown, Words.Unknown);

    public Words this[WhatsAppSource source] => source switch
    {
        WhatsAppSource.Android => Android,
        WhatsAppSource.Web => Web,
        _ => IPhone,
    };

    public IEnumerable<string> All => Android.Items.Concat(Web.Items).Concat(IPhone.Items);
}

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>What reading a chat's file met and passed over or kept as it was; none of it stops the import.</summary>
internal sealed class WhatsAppDiagnostics
{
    // Enough to show a new language in the summary without letting a file fill it.
    private const int MaxUnknownMarkers = 20;
    private const int MaxUnknownMarkerLength = 64;

    /// <summary>Lines before the first date, which are WhatsApp's own.</summary>
    public int PreambleLines { get; set; }

    /// <summary>Web's line saying the export holds only the newest messages.</summary>
    public bool IsCutShort { get; set; }

    public int CutLines { get; set; }

    /// <summary>No date of the file told the day from the month: the separator's usual order was taken.</summary>
    public bool IsDateOrderGuessed { get; set; }

    /// <summary>Of a twelve-hour clock: their hours are kept as written.</summary>
    public SortedSet<string> UnknownHalfDayMarkers { get; } = new(StringComparer.Ordinal);

    /// <summary>Markers of a language or a kind the reader does not know: a text wholly in angle brackets that came more
    /// than once, kept as the text, and iPhone's words in place of media, which stays media of no kind.</summary>
    public SortedSet<string> UnknownMarkers { get; } = new(StringComparer.Ordinal);

    public int UnknownMarkerMessages { get; private set; }

    private readonly HashSet<string> _bracketedTexts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _languageVotes = new(StringComparer.Ordinal);

    /// <summary>The languages most of WhatsApp's own words in the file are of, several when they tie; none when the file
    /// holds no word the reader knows.</summary>
    public IReadOnlyList<string> Languages =>
        _languageVotes.Count == 0 ? [] : [.. _languageVotes.Where(vote => vote.Value == _languageVotes.Values.Max()).Select(vote => vote.Key).Order(StringComparer.Ordinal)];

    public void NoteLanguages(IEnumerable<string> codes)
    {
        foreach (var code in codes)
            _languageVotes[code] = _languageVotes.GetValueOrDefault(code) + 1;
    }

    /// <summary>A text wholly in angle brackets, which someone may have typed: the summary shows an unknown marker's words
    /// and the log, which nothing encrypts, names them, so they are kept only once they repeat, as a marker's do.</summary>
    public void NoteBracketedText(string text)
    {
        UnknownMarkerMessages++;
        if (!_bracketedTexts.Add(text))
            Keep(text);
    }

    /// <summary>Words WhatsApp marked as its own.</summary>
    public void NoteUnknownMarker(string marker)
    {
        UnknownMarkerMessages++;
        Keep(marker);
    }

    private void Keep(string marker)
    {
        if (UnknownMarkers.Count < MaxUnknownMarkers)
            UnknownMarkers.Add(marker.Length > MaxUnknownMarkerLength ? marker[..MaxUnknownMarkerLength] : marker);
    }
}

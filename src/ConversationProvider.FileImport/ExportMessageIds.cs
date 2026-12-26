namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>
/// The ids of one chat's messages for an export that gives none, made from their moments in the order the export lists
/// them: a moment times a thousand, so the ids grow with time as the paging and the seams of the corpus expect, or the
/// one after the chat's last where that would not grow. So the messages of one moment take the ids after its own in
/// turn, and a message listed after a later one takes the id after the chat's last while keeping its own time. Imported
/// sessions keep these ids, so the way they are made never changes.
/// </summary>
public sealed class ExportMessageIds
{
    private const long IdsPerMoment = 1000;

    /// <summary>Of the chat's last message so far; <see cref="long.MinValue"/> before the first.</summary>
    public long Last { get; private set; } = long.MinValue;

    /// <param name="moment">In the unit the export writes its times in.</param>
    public long Next(long moment)
    {
        Last = Math.Max(OfMoment(moment), Last + 1);
        return Last;
    }

    /// <summary>The id of a moment's first message where no message before it took a higher one.</summary>
    public static long OfMoment(long moment) => moment * IdsPerMoment;
}

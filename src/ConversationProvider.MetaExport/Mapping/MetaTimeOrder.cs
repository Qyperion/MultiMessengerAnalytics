namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

internal static class MetaTimeOrder
{
    /// <returns>The list itself when it is oldest first already; otherwise a copy sorted by a sort that keeps the order of
    /// equal times.</returns>
    public static List<T> OldestFirst<T>(List<T> messages, Func<T, long> timestampMs)
    {
        for (var index = 1; index < messages.Count; index++)
        {
            if (timestampMs(messages[index]) < timestampMs(messages[index - 1]))
                return [.. messages.OrderBy(timestampMs)];
        }

        return messages;
    }
}

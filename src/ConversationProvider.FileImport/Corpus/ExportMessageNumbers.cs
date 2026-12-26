using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>Every format writes its message ids as numbers that grow with time, which the paging, the seams of a joined
/// chat and the patches of a chat compare.</summary>
internal static class ExportMessageNumbers
{
    /// <returns>Null for an id that is not a number.</returns>
    public static long? Of(string? messageId) =>
        long.TryParse(messageId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;
}

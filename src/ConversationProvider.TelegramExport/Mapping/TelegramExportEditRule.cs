namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <summary>
/// Telegram moves a message's edit time whenever someone reacts to it, and the export, unlike the API, does not say
/// which edit times are such bumps: every message with reactions is exported as edited. So an edit counts only where a
/// reaction cannot explain it, which undercounts the edits of messages people reacted to. A bot's message with buttons
/// is moved the same way whenever the bot swaps its buttons, which the API hides as well.
/// </summary>
internal static class TelegramExportEditRule
{
    /// <param name="editedLocalTime">The export's <c>edited</c>, in the exporting computer's local time, like the
    /// reaction times it is compared with.</param>
    public static bool IsEdit(bool isForwarded, bool hasBotButtons, string? editedLocalTime, TelegramExportReactionSet reactions)
    {
        if (editedLocalTime is null || isForwarded || hasBotButtons)
            return false;

        if (reactions.Reactions.Count == 0)
            return true;

        if (!reactions.IsEveryReactorListed || reactions.LatestReactionLocalTime is not { } latestReaction)
            return false;

        // Both are ISO local times of one computer, so they order as text.
        return string.CompareOrdinal(editedLocalTime, latestReaction) > 0;
    }
}

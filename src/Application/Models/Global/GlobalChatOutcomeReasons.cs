namespace MultiMessengerAnalytics.Application.Models.Global;

public static class GlobalChatOutcomeReasons
{
    public const string ChannelOutOfScope = "channels are outside the global scope";
    public const string NotInConversationLists = "chat not found in the loaded conversation lists";
    public const string NothingKeptToRecompute =
        "no longer in your chat list and its messages are not kept on this computer, so it was removed from Global";
    public const string BeingLoadedElsewhere = "the chat is being loaded elsewhere in this session";
    public const string NoSummaryToRecompute = "no summary to recompute";
    public const string LoadFailed = "chat load failed — see the logs";
    public const string NotSaved = "the result could not be saved — see the logs";
    public const string NoOutcomeRecorded = "the chat finished without recording an outcome";
}

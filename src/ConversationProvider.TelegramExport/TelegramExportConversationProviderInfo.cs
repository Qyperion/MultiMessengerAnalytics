namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport;

public class TelegramExportConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, imageFileName: null, "No sign-in: the result.json of an export made in Telegram Desktop.")
{
    public const string MessengerDisplayName = "Telegram";

    public override FileImportGuide ImportGuide { get; } = new()
    {
        Accept = ".json,application/json",
        Extensions = [".json"],
        Intro = "Choose the **result.json** file of an export made in Telegram Desktop.",
        PickLabel = "Choose result.json",
        Steps =
        [
            "In **Telegram Desktop** open **Settings**, then **Advanced** and **Export Telegram data**.",
            "Tick **Account information** and the chats you want: personal chats, bot chats, private groups, private and "
            + "public channels. Under the groups leave **Only my messages** unticked.",
            "Untick photos, videos and every other kind of media: the app reads only the messages, and the export is done sooner.",
            "Set the format to **Machine-readable JSON** and press **Export**.",
            "When it is done, press **Show my data** and choose the **result.json** of that folder here.",
        ],
        Notes =
        [
            "Only **Telegram Desktop**, the app for Windows, macOS and Linux from desktop.telegram.org, makes this export: Telegram on a phone and in the browser does not.",
            "To add or update one chat, open it in Telegram Desktop, press **⋮**, then **Export chat history**, and set the same format.",
        ],
        Asides = ["On a device you signed in to less than a day ago Telegram makes you wait 24 hours before it starts an export."],
        WrongFileType =
            "This file is not JSON. In the export window of Telegram Desktop set the format to “Machine-readable JSON”, "
            + "export again and choose the new result.json.",
        UpdateRule = "An export of the whole account replaces the chats, the export of one chat adds or replaces that chat.",
        UnknownContent = "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.",
        OtherExportFormat =
            "This export was made by Telegram Desktop from before June 2022, which did not write the exact time of a message. "
            + "Update Telegram Desktop, export the chats again and choose the new result.json.",
        MakeAgain = "Make the export again and choose the new result.json.",
        NothingInAccount = "Tick personal chats, private groups or channels in the export window and export again.",
        NothingInOneChat = "Export a personal chat, a private group or a channel.",
    };

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "Telegram export";
}

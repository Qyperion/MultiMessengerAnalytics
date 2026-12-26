using MultiMessengerAnalytics.ConversationProvider.MetaExport;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger;

public class MessengerConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, "messenger.png", "No sign-in: the ZIP archives of your Messenger chats.")
{
    // "Messenger" alone reads as any messenger; the company's name tells which one.
    public const string MessengerDisplayName = "Facebook Messenger";

    public override FileImportGuide ImportGuide { get; } = new()
    {
        Accept = FileImportGuide.ZipArchiveAccept,
        Extensions = [".zip"],
        Intro = "Choose a **ZIP archive** of your Messenger chats. They come in two archives, made in different places: either can come first, and the other is added after it.",
        PickLabel = "Choose the ZIP archive",
        Ways =
        [
            new()
            {
                Part = MessengerExportParts.Export,
                Title = "Chats before end-to-end encryption",
                Intro = "Choose the **ZIP archive** of the export of your Facebook information.",
                AddLabel = "Add the archive of chats before end-to-end encryption",
                Absent = "Chats from before end-to-end encryption come in an archive of their own, not added yet.",
                Places = MetaExportGuide.PlacesOf(
                    "Facebook",
                    settingsInBrowser: "On **facebook.com** press your profile picture, then **Settings & privacy** and **Settings**.",
                    settingsInApp: "In the **Facebook** app, not in Messenger, open the menu **☰**, then **Settings & privacy** and **Settings**."),
            },
            new()
            {
                Part = MessengerExportParts.SecureStorage,
                Title = "End-to-end encrypted chats",
                Intro = "Choose the **ZIP archive** of your end-to-end encrypted chats.",
                AddLabel = "Add the archive of end-to-end encrypted chats",
                Absent = "End-to-end encrypted chats come in an archive of their own, not added yet.",
                Steps =
                [
                    "On a computer open **facebook.com** in the browser, then **Messenger**. The phone apps do not download these chats.",
                    "Beside **Chats** press **Options**, then **Chat history**.",
                    "Under **Last backup** press **Download chat backup**.",
                    "Choose the downloaded archive here without unpacking it.",
                ],
            },
        ],
        Notes = ["A chat that became encrypted is in both archives: its two parts are joined into one chat."],
        Asides = ["New messages of an encrypted chat come only in its archive, so that is the one to download again later."],
        WrongFileType = "This file is not a ZIP archive. Choose the archive as you downloaded it, without unpacking it.",
        UpdateRule = "A new archive replaces the chats of its own kind; the chats of the other archive stay.",
        UnknownContent = "This archive holds no Messenger chats. Choose the export of your Facebook information made with Messages selected, or the download of your encrypted chats.",
        OtherExportFormat = MetaExportGuide.OtherExportFormat,
        OtherMessenger = "This is an export of an Instagram account. To import it, choose Instagram on the sign-in page.",
        Repacked = FileImportGuide.RepackedArchive("Choose the archive as you downloaded it."),
        MakeAgain = "Download the archive again.",
        NothingInAccount = MetaExportGuide.NothingInAccount,
        NothingInOneChat = MetaExportGuide.NothingInOneChat,
    };

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "Messenger export";
}

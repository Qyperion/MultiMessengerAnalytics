using MultiMessengerAnalytics.ConversationProvider.MetaExport;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram;

public class InstagramConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, "instagram.png", "No sign-in: the ZIP archive of an export of your account.")
{
    public const string MessengerDisplayName = "Instagram";

    public override FileImportGuide ImportGuide { get; } = new()
    {
        Accept = FileImportGuide.ZipArchiveAccept,
        Extensions = [".zip"],
        Intro = "Choose the **ZIP archive** of an export of your Instagram account.",
        PickLabel = "Choose the ZIP archive",
        Places = MetaExportGuide.PlacesOf(
            MessengerDisplayName,
            settingsInBrowser: "On **instagram.com** press **More**, then **Settings**.",
            settingsInApp: "In the **Instagram** app open your profile and tap **☰** at the top."),
        Notes = ["If Instagram splits the export into several archives, only the one you choose is read."],
        Asides = ["A new archive with a shorter date range shortens the history; you will see what changes before it applies."],
        WrongFileType = "This file is not a ZIP archive. Choose the archive Instagram gave you, without unpacking it.",
        UpdateRule = "A new export replaces the chats.",
        UnknownContent = "This archive holds no Instagram chats. Make the export again with Messages selected and choose the new archive.",
        OtherExportFormat = MetaExportGuide.OtherExportFormat,
        OtherMessenger = "This is an export of a Facebook account. To import its Messenger chats, choose Facebook Messenger on the sign-in page.",
        Repacked = FileImportGuide.RepackedArchive("Choose the archive as Instagram gave it."),
        MakeAgain = "Download the archive again or make a new export.",
        NothingInAccount = MetaExportGuide.NothingInAccount,
        NothingInOneChat = MetaExportGuide.NothingInOneChat,
    };

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "Instagram export";
}

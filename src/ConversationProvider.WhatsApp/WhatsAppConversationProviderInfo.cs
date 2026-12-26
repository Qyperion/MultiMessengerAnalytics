using MultiMessengerAnalytics.ConversationProvider.FileImport;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

public class WhatsAppConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, "whatsapp.png", "No sign-in: the export of a WhatsApp chat.")
{
    public const string MessengerDisplayName = "WhatsApp";

    internal const int WebExportNewestMessages = 100_000;

    public override FileImportGuide ImportGuide { get; } = new()
    {
        Accept = $"{FileImportGuide.ZipArchiveAccept},.txt,text/plain",
        Extensions = [".zip", ".txt"],
        Intro = "Choose the files that WhatsApp's **Export chat** made, **one file a chat**: several at once, or one now and the others later.",
        PickLabel = "Choose the exported chats",
        TakesSeveralFiles = true,
        Places =
        [
            new()
            {
                Title = "Android",
                Steps =
                [
                    "In **WhatsApp** open the chat and tap **⋮**, then **More** and **Export chat**.",
                    "Choose **Without media**.",
                    "Send the file to yourself, by email for example, or save it to a cloud drive.",
                    "Download it on this computer and choose it here as it is, **.txt** or **.zip**.",
                ],
                Notes = ["Media are not needed: the app reads only the text of the chat. Without them the file does not say what kind of file an attachment was and leaves out its caption."],
            },
            new()
            {
                Title = "iPhone",
                Steps =
                [
                    "In **WhatsApp** open the chat and tap the name of the contact or the group at the top.",
                    "Tap **Export Chat** further down, then **Without Media**: the app reads only the text of the chat.",
                    "Send the file to yourself, by email for example, or save it to iCloud Drive in Files.",
                    "Download the **.zip** file on this computer and choose it here without unpacking it.",
                ],
            },
            new()
            {
                Title = "WhatsApp Web",
                Steps =
                [
                    "On **web.whatsapp.com** open the chat and press **⋮**, then **Export chat**.",
                    "Choose **All messages** and press **Export**.",
                    "Choose the downloaded **.zip** file here without unpacking it.",
                ],
                Notes = [string.Create(CultureInfo.InvariantCulture, $"WhatsApp Web gives the newest {WebExportNewestMessages:N0} messages of a chat.")],
            },
        ],
        Notes =
        [
            "A very long chat is exported without its oldest messages. An older export of the same chat fills them in: import both, in either order.",
            "WhatsApp in **English** tells the most: in another language the app may not know the words for calls, edited messages and who joined or left a group.",
        ],
        Asides =
        [
            "The file gives times as the device showed them, with no time zone: the app reads them in the time zone of your settings.",
            "The export holds no reactions.",
            "A chat with **advanced chat privacy** turned on cannot be exported.",
        ],
        UpdateRule = "Each file adds its chat. A file of a chat that is already here replaces it from the file's first message to its last and keeps what is older or newer; the other chats stay.",
        WrongFileType = "This is not a file of a chat export. In WhatsApp open the chat, use Export chat and choose the .zip or .txt file it makes.",
        UnknownContent = "This is not a WhatsApp chat export: no line at its start begins with a date. In WhatsApp open the chat and use Export chat.",
        OtherExportFormat =
            "The app cannot read the dates in this file. If the phone shows years of another calendar, such as the Buddhist one, set it to the Gregorian calendar and export the chat again.",
        UnreadableDates =
            "The app cannot read this file: most of its messages carry a date or a time that does not exist. Export the chat again and choose the file as WhatsApp made it.",
        OtherLanguage = "The file writes the time before the date, which the app cannot read. Set WhatsApp to English and export the chat again.",
        OtherMessenger = "This is an export of another messenger. To import it, choose that messenger on the sign-in page.",
        Repacked = FileImportGuide.RepackedArchive("Choose the archive as WhatsApp made it."),
        Unpacked = "This is the text out of a WhatsApp Web export, and alone it does not say whose chat it is. Choose the .zip file itself, without unpacking it.",
        MakeAgain = "Export the chat again.",
        NothingInAccount = FileImportSkips.ChatsAnalyzed,
        NothingInOneChat = "Choose the export of another chat.",
    };

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "WhatsApp export";
}

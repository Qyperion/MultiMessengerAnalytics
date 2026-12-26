using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Signal;

public class SignalConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, "signal.png", "No sign-in: the export of your Signal chats.")
{
    public const string MessengerDisplayName = "Signal";

    public override FileImportGuide ImportGuide { get; } = new()
    {
        Accept = ".jsonl",
        Extensions = [".jsonl"],
        Intro = "Choose the file **main.jsonl** from the folder of an export of your Signal chats.",
        PickLabel = "Choose main.jsonl",
        Places =
        [
            new()
            {
                Title = "Computer",
                Steps =
                [
                    "In **Signal** open **Settings**, then **Chats**. Beside **Export chat history** press **Export**.",
                    "Leave **Include media** unticked, as the app reads only the messages, and press **Continue**.",
                    "Confirm with the lock of the computer and choose where to save the export.",
                    "In the new folder, its name starting with **signal-export-**, choose **main.jsonl**.",
                ],
                Notes = ["Signal on a computer exports only what it holds: if it was linked without the message history, make the export on the phone."],
            },
            new()
            {
                Title = "Android",
                Steps =
                [
                    "In **Signal** tap your profile picture, then **Settings**, **Chats** and **Export chat history**.",
                    "Confirm with the lock of the phone and choose the export without media: the app reads only the messages.",
                    "Choose a folder, such as Downloads. Signal makes a new folder in it, its name starting with **signal-export-**.",
                    "Copy **main.jsonl** from the new folder to this computer and choose it here.",
                ],
            },
            new()
            {
                Title = "iPhone",
                Steps =
                [
                    "In **Signal** tap your profile picture, then **Settings**, **Chats** and **Export Chats**.",
                    "Confirm with the lock of the phone and tap **Export Without Media**: the app reads only the messages.",
                    "Tap **Choose Folder** and choose one in Files. Signal makes a new folder in it, its name starting with **signal-export-**.",
                    "Tap **View in Files**, copy **main.jsonl** from the new folder to this computer and choose it here.",
                ],
            },
        ],
        Notes =
        [
            "If your Signal has no export in **Chats**, update it.",
            "Disappearing messages are not in the export: Signal leaves them out.",
        ],
        Asides = ["The export lies on the disk unencrypted: once its chats are imported, the folder can be deleted."],
        UpdateRule = "A new export replaces all the chats. A group renamed since the last export comes as a new chat.",
        WrongFileType = "Choose the file main.jsonl from the folder of the export.",
        UnknownContent = "This is not the main.jsonl of a Signal export. Choose the file main.jsonl from the folder Export chat history made.",
        OtherExportFormat = "This looks like a Signal backup, which is encrypted. In Signal use Export chat history instead and choose the main.jsonl it makes.",
        MakeAgain = "Export the chat history again.",
        NothingInAccount = FileImportSkips.ChatsAnalyzed,
        NothingInOneChat = "Choose the main.jsonl of an export of your whole account.",
    };

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "Signal export";
}

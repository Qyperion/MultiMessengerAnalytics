using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.IO.Compression;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;

/// <summary>Chats written the way each source of WhatsApp's "Export chat" writes them. Every name and text is made
/// up.</summary>
internal static class WhatsAppFiles
{
    public const string Lrm = "\u200E";

    public const string AndroidDate = "19.11.26, 20:21 - ";
    public const string WebDate = "[11/19/26, 8:21:47 PM] ";
    public const string IPhoneDate = "[19.11.26, 20:21:47] ";

    public const string AndroidTextName = "WhatsApp Chat with Alex.txt";

    /// <summary>Android and Web end every line with a line feed, the last one too.</summary>
    public static string Lines(params string[] lines) => string.Concat(lines.Select(line => line + "\n"));

    /// <summary>iPhone ends a message with a carriage return and a line feed; a line feed inside one stays bare.</summary>
    public static string IPhoneLines(params string[] messages) => string.Concat(messages.Select(message => message + "\r\n"));

    /// <summary>One message of Alex's in the shape of the source, the rest of its lines included in the text.</summary>
    public static string MessageOf(WhatsAppSource source, string text, string author = "Alex") => source switch
    {
        WhatsAppSource.Android => Lines($"{AndroidDate}{author}: {text}"),
        WhatsAppSource.Web => Lines($"{WebDate}{author}: {text}"),
        _ => IPhoneLines($"{IPhoneDate}{author}: {text}"),
    };

    /// <summary>The text in the archive its source makes: Web's <c>chat.txt</c> with <c>chat.md</c>, Android's text
    /// file, iPhone's <c>_chat.txt</c>.</summary>
    public static byte[] ArchiveOf(WhatsAppSource source, string text) => source switch
    {
        WhatsAppSource.Web => WebArchive(text),
        WhatsAppSource.Android => Archive((AndroidTextName, Utf8(text))),
        _ => Archive(("_chat.txt", Utf8(text))),
    };

    public static byte[] WebArchive(string text, string markdown = "# WhatsApp Chat Export: Alex\n") =>
        Archive(("chat.txt", Utf8(text)), ("chat.md", Utf8(markdown)));

    /// <summary>Sizes after each entry's data, as Android writes its archive.</summary>
    public static byte[] Archive(params (string Name, byte[] Content)[] entries) =>
        ZipArchives.BuildUnseekableFromBytes(CompressionLevel.Optimal, entries);

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    public static async Task<WhatsAppChat> ReadAsync(byte[] file) =>
        await WhatsAppChatReader.ReadAsync(ZipArchives.Upload(file), cancellationToken: TestContext.Current.CancellationToken);

    public static Task<WhatsAppChat> ReadTextAsync(string text) => ReadAsync(Utf8(text));

    /// <summary>The one entry a message of Alex's makes, in the source's archive.</summary>
    public static async Task<WhatsAppEntry> ReadMessageAsync(WhatsAppSource source, string text) =>
        (await ReadAsync(ArchiveOf(source, MessageOf(source, text)))).Entries.Single();

    // What tempts a reader to make up the kinds of data the file does not hold: an edit's mark, a missed call and a
    // group's events on a phone; a forward's mark, an album's line and a call on Web.
    public static readonly byte[] PhoneGroupOfEveryKind = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
        "19.11.26, 20:20 - Ostap created group \"Weekend hike\"",
        "19.11.26, 20:20 - Ostap added Alex",
        "19.11.26, 20:21 - Alex: hi <This message was edited>",
        "19.11.26, 20:22 - Ostap: Missed voice call",
        "19.11.26, 20:23 - Daria: ",
        "19.11.26, 20:23 - Daria: <Media omitted>",
        "19.11.26, 20:24 - Daria: IMG-20261119-WA0001.jpg (file attached)",
        "19.11.26, 20:25 - Alex: location: https://maps.google.com/?q=50.45,30.52",
        "19.11.26, 20:25 - Alex: at *noon* sharp",
        "19.11.26, 20:26 - Alex left"))));

    public static readonly byte[] WebGroupOfEveryKind = WebArchive(Lines(
        "Messages and calls are end-to-end encrypted.",
        "[11/19/26, 8:21:47 PM] - You added Daria",
        "[11/19/26, 8:21:48 PM] Alex: [Forwarded] look at this <This message was edited>",
        "[11/19/26, 8:21:49 PM] Daria: <2 photos (album)>",
        "[11/19/26, 8:21:49 PM] Daria: <image omitted> the lake",
        "[11/19/26, 8:21:49 PM] Daria: <image omitted>",
        "[11/19/26, 8:21:50 PM] Daria: <voice message omitted>",
        "[11/19/26, 8:21:51 PM] You: <sticker omitted>",
        "[11/19/26, 8:21:52 PM] - [Call]"), "# WhatsApp Chat Export: Hike\n\n" + string.Join("\n\n",
        "[20:21] __You added Daria__",
        "[20:21] **Alex:** look at this",
        "[20:21] **Daria:** [Photos (album)]",
        "[20:21] **Daria:** [Image] the lake",
        "[20:21] **Daria:** [Image]",
        "[20:21] **Daria:** [Voice message]",
        "[20:21] **You:**\n> _Alex: look at this_\n[Sticker]",
        "[20:21] __[Call]__") + "\n");

    // iPhone tells what the others do not: every call with its kind and length.
    public static readonly byte[] IPhoneChatOfEveryKind = Archive(("_chat.txt", Utf8(IPhoneLines(
        $"[19.11.26, 20:20:00] Alex: {Lrm}Messages and calls are end-to-end encrypted. Only people in this chat can read, listen to, or share them.",
        $"[19.11.26, 20:21:47] Alex: hi {Lrm}<This message was edited>",
        $"[19.11.26, 20:22:10] Ostap: {Lrm}Voice call, {Lrm}43 sec",
        $"[19.11.26, 20:23:00] Alex: {Lrm}Missed video call, {Lrm}Tap to call back",
        "[19.11.26, 20:23:30] Ostap: _never_",
        "[19.11.26, 20:24:00] Ostap:",
        $"{Lrm}[19.11.26, 20:24:00] Ostap: {Lrm}image omitted",
        $"{Lrm}[19.11.26, 20:24:01] Ostap: {Lrm}image omitted"))));
}

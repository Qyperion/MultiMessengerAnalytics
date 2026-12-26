using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

/// <summary>The accounts of the file providers besides Telegram's export: each holds the small world's chat of every day
/// and its group of five, with a chat rendering tends to break on, all of the small world's owner.</summary>
public static class ProviderSubjects
{
    // The tabs that show nothing but one kind of data, by their path in the strip.
    private static readonly string[] Calls = ["Calls"];
    private static readonly string[] Reactions = ["Engagement › Reactions", "Interactions › Reactions"];
    private static readonly string[] Forwards = ["Media › Forwards"];
    private static readonly string[] Edits = ["Engagement › Edits"];
    private static readonly string[] ReplyLinks = ["Interactions › Network", "Interactions › Communities"];
    private static readonly string[] RosterJoins = ["Interactions › Invites"];

    // Influence ranks a group's members by the replies and reactions they draw.
    private static readonly string[] Influence = ["Influence"];

    /// <summary>In the order the files are chosen: the chat from Android first, as it tells the owner the group needs.</summary>
    private static readonly (Chat Chat, WhatsAppDevice Device)[] WhatsAppFiles =
    [
        (SmallWorldChat(WalkSubjects.RichChat), WhatsAppDevice.Android),
        (SmallWorldChat(WorldGenerator.FadedPartner.FullName), WhatsAppDevice.IPhone),
        (SmallWorldChat(WorldGenerator.SmallGroupName), WhatsAppDevice.Web),
        (EdgeCase("Only the partner wrote"), WhatsAppDevice.Android),
    ];

    public static ProviderSubject Instagram { get; } = new(
        "instagram",
        InstagramConversationProviderInfo.MessengerDisplayName,
        WorldOf(EdgeCase("Emoji and right-to-left names")),
        ExportSignIn.Instagram,
        _ => [.. Edits, .. ReplyLinks, .. RosterJoins]);

    public static ProviderSubject Messenger { get; } = new(
        "messenger",
        MessengerConversationProviderInfo.MessengerDisplayName,
        WorldOf(EdgeCase("Attachments only")),
        ExportSignIn.FacebookMessenger,
        _ => [.. Forwards, .. Edits, .. ReplyLinks, .. RosterJoins]);

    public static ProviderSubject Signal { get; } = new(
        "signal",
        SignalConversationProviderInfo.MessengerDisplayName,
        WorldOf(EdgeCase("Nameless member")),
        ExportSignIn.Signal,
        _ => [.. Forwards, .. RosterJoins]);

    /// <summary>A chat of each device the writer writes, as each tells different things.</summary>
    public static ProviderSubject WhatsApp { get; } = new(
        "whatsapp",
        WhatsAppConversationProviderInfo.MessengerDisplayName,
        new World(WalkSubjects.SmallWorld.Owner, [.. WhatsAppFiles.Select(file => file.Chat)]),
        world => ExportSignIn.WhatsApp(world, world.Chats.Select(chat => (chat, DeviceOf(chat)))),
        chat => WhatsAppAbsentTabs(chat, DeviceOf(chat)));

    private static World WorldOf(Chat edgeCase) =>
        new(WalkSubjects.SmallWorld.Owner, [SmallWorldChat(WalkSubjects.RichChat), SmallWorldChat(WorldGenerator.SmallGroupName), edgeCase]);

    private static Chat SmallWorldChat(string name) => WalkSubjects.ChatOf(WalkSubjects.SmallWorld, name);

    private static WhatsAppDevice DeviceOf(Chat chat) => WhatsAppFiles.Single(file => file.Chat.Id == chat.Id).Device;

    private static Chat EdgeCase(string name) => EdgeCases.ChatOf(name, WalkSubjects.SmallWorld.Owner);

    // WhatsApp keeps no reaction and no join date anywhere; calls come only from iPhone, forwards and replies only from
    // the web, edits only from a phone.
    private static IReadOnlyList<string> WhatsAppAbsentTabs(Chat chat, WhatsAppDevice device) =>
    [
        .. Reactions,
        .. RosterJoins,
        .. device == WhatsAppDevice.IPhone ? [] : Calls,
        .. device == WhatsAppDevice.Web ? Edits : [.. Forwards, .. ReplyLinks, .. chat.Kind == ChatKind.Group ? Influence : []],
    ];
}

using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>A sign-in with an export, as the sign-in page offers it.</summary>
/// <param name="Messenger">The messenger's card on the sign-in page.</param>
/// <param name="Way">The way into the messenger, by its title, when the messenger offers more than one.</param>
/// <param name="Files">The files chosen at once on the file step.</param>
public sealed record ExportSignIn(string Messenger, string? Way, IReadOnlyList<FilePayload> Files)
{
    /// <summary>The author to pick when the export does not tell whose it is.</summary>
    public string? Owner { get; init; }

    /// <summary>The parts of the export added from the summary after the first, in turn.</summary>
    public IReadOnlyList<ExportPart> LaterParts { get; init; } = [];

    /// <summary>The world written as Telegram Desktop's export.</summary>
    public static ExportSignIn Telegram(World world) => new(
        "Telegram",
        "Import an export",
        [new FilePayload { Name = TelegramDesktopExport.FileName, MimeType = "application/json", Buffer = TelegramDesktopExport.Write(world) }]);

    public static ExportSignIn Instagram(World world) =>
        new(InstagramConversationProviderInfo.MessengerDisplayName, null, [Payload(InstagramExport.Write(world))]);

    /// <summary>The world's chats before end-to-end encryption first, then the encrypted ones added as the second part.</summary>
    public static ExportSignIn FacebookMessenger(World world) =>
        new(MessengerConversationProviderInfo.MessengerDisplayName, null, [Payload(MessengerExport.Account(world))])
        {
            LaterParts = [new ExportPart(MessengerPart(MessengerExportParts.SecureStorage).AddLabel, Payload(MessengerExport.SecureStorage(world)))],
        };

    public static FileImportWay MessengerPart(int part) =>
        new MessengerConversationProviderInfo().ImportGuide.Ways.Single(way => way.Part == part);

    public static ExportSignIn Signal(World world) =>
        new(SignalConversationProviderInfo.MessengerDisplayName, null, [Payload(SignalHistoryExport.Write(world))]);

    /// <summary>Each chat written on its device, all chosen at once.</summary>
    public static ExportSignIn WhatsApp(World world, IEnumerable<(Chat Chat, WhatsAppDevice Device)> chats) => new(
        WhatsAppConversationProviderInfo.MessengerDisplayName,
        null,
        [.. chats.Select(chat => Payload(WhatsAppChatExport.Write(world, chat.Chat, chat.Device)))]);

    public static FilePayload Payload(ExportedFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return new FilePayload { Name = file.Name, MimeType = file.MimeType, Buffer = file.Content };
    }
}

/// <summary>A part of an export added from the summary of the parts imported before it.</summary>
/// <param name="AddLabel">The label of the summary's button that adds it.</param>
public sealed record ExportPart(string AddLabel, FilePayload File);

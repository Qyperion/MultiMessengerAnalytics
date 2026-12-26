using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>A world written as a Telegram Desktop export and imported by its provider.</summary>
internal static class ImportedTelegramExport
{
    public static Task<ImportedExport> OfAsync(World world) => ImportedExport.OfAsync(
        new TelegramExportDataProvider(new RecordingConversationProviderCache()),
        new ExportedFile(TelegramDesktopExport.FileName, "application/json", TelegramDesktopExport.Write(world)));
}

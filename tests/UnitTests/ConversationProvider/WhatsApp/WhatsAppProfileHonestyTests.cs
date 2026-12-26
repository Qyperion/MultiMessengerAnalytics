using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;

public class WhatsAppProfileHonestyTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static Task<WhatsAppDataProvider> OpenAsync() => FileImports.OpenAsync(new WhatsAppDataProvider(new RecordingConversationProviderCache()));

    [Fact]
    public async Task TheMessagesOfTheFiles_CarryExactlyTheKindsItsProviderLists()
    {
        // Arrange
        var profile = (await OpenAsync()).Profile;
        var phone = new RecordingCorpusSink();
        var web = new RecordingCorpusSink();
        var iPhone = new RecordingCorpusSink();

        // Act
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(PhoneGroupOfEveryKind), new ExportFile("Weekend hike.zip", TestTimeZones.Kyiv), phone, cancellationToken: Cancellation);
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(WebGroupOfEveryKind), new ExportFile("Hike.zip", TestTimeZones.Kyiv, KnownOwner: WhatsAppAccount.WebOwner), web, cancellationToken: Cancellation);
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(IPhoneChatOfEveryKind), new ExportFile("Alex.zip", TestTimeZones.Kyiv), iPhone, cancellationToken: Cancellation);
        List<DtoMessage> messages = [.. phone.Started.Concat(web.Started).Concat(iPhone.Started).SelectMany(conversation => conversation.Messages)];

        // Assert
        messages.Count(message => message.Media.Type == DtoMediaType.Photo).Should().Be(5, "every photo of an album is a message of its own");
        ProviderDataEvidence.ShouldMatch(profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(profile, messages);
        foreach (var sink in new[] { phone, web, iPhone })
        {
            var chat = sink.Completed.Single();
            ProviderDataEvidence.ShouldMatchChat(profile, chat.Dialog?.Data ?? chat.Chat?.Data, sink.Started.Single().Messages);
        }
    }
}

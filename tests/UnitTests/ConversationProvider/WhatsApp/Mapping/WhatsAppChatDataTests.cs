using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppChatDataTests
{
    private static async Task<(ProviderData? Data, List<DtoMessage> Messages)> ReadAndroidAsync(params string[] lines)
    {
        var sink = new RecordingCorpusSink();
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(Archive((AndroidTextName, Utf8(Lines(lines))))), new ExportFile("Alex.zip", TestTimeZones.Kyiv), sink,
            cancellationToken: TestContext.Current.CancellationToken);
        return (sink.Completed.Single().Dialog!.Data, sink.Started.Single().Messages);
    }

    [Fact]
    public async Task Languages_AreThoseOfWhatsAppsOwnWords_NotOfWhatPeopleWrote()
    {
        // Act
        var english = await ReadAsync(Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
            "19.11.26, 20:21 - Alex: Привіт",
            "19.11.26, 20:22 - Alex: <Media omitted>")))));
        var ukrainian = await ReadAsync(Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 20:21 - Alex: hi",
            "19.11.26, 20:22 - Alex: <Медіа пропущено>")))));
        var unknown = await ReadAsync(Archive((AndroidTextName, Utf8(Lines("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Alex: <Medios omitidos>")))));

        // Assert
        english.Diagnostics.Languages.Should().Equal("en");
        ukrainian.Diagnostics.Languages.Should().Equal("uk");
        unknown.Diagnostics.Languages.Should().BeEmpty();
    }

    [Fact]
    public async Task APhonesChatInALanguageTheReaderKnows_TellsItsEdits_WithNoTimeOfTheirOwn()
    {
        // Act
        var (data, messages) = await ReadAndroidAsync(
            "19.11.26, 20:20 - Повідомлення та дзвінки захищено наскрізним шифруванням.",
            "19.11.26, 20:21 - Alex: hi <Це повідомлення було відредаговано>",
            "19.11.26, 20:22 - Ostap: hello");

        // Assert
        data.Should().HaveFlag(ProviderData.Edits).And.NotHaveFlag(ProviderData.EditDates);
        messages[0].EditDate.Should().Be(messages[0].Date, "the edit's own time is not in the file");
        messages[1].EditDate.Should().BeNull();
    }

    [Theory]
    [InlineData("Messages and calls are end-to-end encrypted.", "[Forwarded]", true)]
    [InlineData("Повідомлення й дзвінки захищено наскрізним шифруванням.", "[Переслано]", true)]
    [InlineData("Nachrichten und Anrufe sind Ende-zu-Ende-verschlüsselt.", "[Forwarded]", false)]
    public async Task AWebChat_TellsItsForwards_OnlyInALanguageWhoseMarkOfAForwardIsKnown(string encryption, string mark, bool tellsForwards)
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var text = Lines(encryption, $"[11/19/26, 8:21:47 PM] - {encryption}", $"[11/19/26, 8:21:48 PM] Alex: {mark} look");

        // Act
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(WebArchive(text)), new ExportFile("Alex.zip", TestTimeZones.Kyiv, KnownOwner: WhatsAppAccount.WebOwner), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        sink.Completed.Single().Dialog!.Data!.Value.HasFlag(ProviderData.Forwards).Should().Be(tellsForwards);
        (sink.Started.Single().Messages.Single().ForwardInfo is not null).Should().Be(tellsForwards);
    }

    [Fact]
    public async Task APhonesChat_TellsItsFormatting_InAnyLanguage_AndKeepsTheMarksInTheText()
    {
        // Act
        var (data, messages) = await ReadAndroidAsync("19.11.26, 20:21 - Alex: at *noon* sharp", "19.11.26, 20:22 - Ostap: 2*3*4");

        // Assert
        data.Should().HaveFlag(ProviderData.Formatting);
        messages[0].Text.Should().Be("at *noon* sharp");
        messages[0].Entities.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Type = DtoTextEntityType.Bold, Offset = 4, Length = 4 });
        messages[1].Entities.Should().BeEmpty();
    }

    [Fact]
    public async Task APhonesChatInALanguageTheReaderDoesNotKnow_TellsNoEdits()
    {
        // Act
        var (data, messages) = await ReadAndroidAsync("19.11.26, 20:21 - Alex: hi <Mensaje editado>", "19.11.26, 20:22 - Ostap: hello");

        // Assert
        data.Should().NotHaveFlag(ProviderData.Edits, "an edit in words the reader does not know would read as a message never edited");
        messages.Should().OnlyContain(message => message.EditDate == null);
    }
}

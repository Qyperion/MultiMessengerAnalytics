using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppAlbumsTests
{
    [Fact]
    public async Task Of_AnAndroidAlbum_TakesTheMediaOfItsAuthorInItsMinute()
    {
        // Arrange
        var chat = await ReadAsync(Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 20:21 - Alex: ",
            "19.11.26, 20:21 - Alex: <Media omitted>",
            "19.11.26, 20:21 - Alex: <Media omitted>",
            "19.11.26, 20:21 - Daria: <Media omitted>",
            "19.11.26, 20:22 - Alex: ",
            "19.11.26, 20:22 - Alex: <Media omitted>",
            "19.11.26, 20:23 - Alex: <Media omitted>")))));

        // Act
        var albums = WhatsAppAlbums.Of(chat);

        // Assert
        Enumerable.Range(0, chat.Entries.Count).Select(albums.FirstItemOf).Should().Equal(null, 1, 1, null, null, 5, null);
    }

    [Fact]
    public async Task Of_AWebAlbum_TakesTheMediaOfItsAuthorInItsSecond()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines(
            "[11/19/26, 8:21:49 PM] Daria: <2 photos (album)>",
            "[11/19/26, 8:21:49 PM] Daria: <image omitted> the lake",
            "[11/19/26, 8:21:49 PM] Daria: <image omitted>",
            "[11/19/26, 8:21:50 PM] Daria: <image omitted>")));

        // Act
        var albums = WhatsAppAlbums.Of(chat);

        // Assert
        Enumerable.Range(0, chat.Entries.Count).Select(albums.FirstItemOf).Should().Equal(null, 1, 1, null);
    }

    [Fact]
    public async Task ReadAsync_AnIPhoneAlbumLine_IsAWrapperBeforeItsPhotos_AndNoMessageBeforeAText()
    {
        // Act
        var chat = await ReadAsync(Archive(("_chat.txt", Utf8(IPhoneLines(
            "[19.11.26, 20:21:47] Alex:",
            $"{Lrm}[19.11.26, 20:21:47] Alex: {Lrm}image omitted",
            $"{Lrm}[19.11.26, 20:21:48] Alex: {Lrm}image omitted",
            $"{Lrm}[19.11.26, 20:21:50] Alex: {Lrm}video omitted",
            "[19.11.26, 20:22:10] Alex:",
            "[19.11.26, 20:22:11] Alex: hi")))));

        // Assert
        chat.Entries.Select(entry => (entry.Kind, entry.Author, entry.Media)).Should().Equal(
            (WhatsAppEntryKind.AlbumWrapper, "Alex", WhatsAppMedia.None),
            (WhatsAppEntryKind.Message, "Alex", WhatsAppMedia.Photo),
            (WhatsAppEntryKind.Message, "Alex", WhatsAppMedia.Photo),
            (WhatsAppEntryKind.Message, "Alex", WhatsAppMedia.Video),
            (WhatsAppEntryKind.Service, "Alex", WhatsAppMedia.None),
            (WhatsAppEntryKind.Message, "Alex", WhatsAppMedia.None));
    }

    [Fact]
    public async Task ReadAsync_ThePhotosOfAnAlbum_ShareTheIdOfItsFirst_AndAPhonesChatListsAlbums()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var file = Archive((AndroidTextName, Utf8(Lines(
            "19.11.26, 20:21 - Alex: ",
            "19.11.26, 20:21 - Alex: <Media omitted>",
            "19.11.26, 20:21 - Alex: <Media omitted>",
            "19.11.26, 20:22 - Ostap: nice"))));

        // Act
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(file), new ExportFile("Alex.zip", TestTimeZones.Kyiv), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var messages = sink.Started.Single().Messages;
        messages.Select(message => message.GroupedId).Should().Equal(messages[0].MessageId, messages[0].MessageId, string.Empty);
        sink.Completed.Single().Dialog!.Data.Should().HaveFlag(ProviderData.Albums);
    }

    [Fact]
    public async Task Of_AnIPhoneAlbum_TakesTheMediaOfItsAuthorInItsMinute()
    {
        // Arrange
        var chat = await ReadAsync(Archive(("_chat.txt", Utf8(IPhoneLines(
            "[19.11.26, 20:21:47] Alex:",
            $"{Lrm}[19.11.26, 20:21:47] Alex: {Lrm}image omitted",
            $"{Lrm}[19.11.26, 20:21:48] Alex: {Lrm}image omitted",
            $"{Lrm}[19.11.26, 20:21:59] Alex: {Lrm}video omitted",
            $"{Lrm}[19.11.26, 20:22:00] Alex: {Lrm}image omitted")))));

        // Act
        var albums = WhatsAppAlbums.Of(chat);

        // Assert
        Enumerable.Range(0, chat.Entries.Count).Select(albums.FirstItemOf).Should().Equal(null, 1, 1, 1, null);
    }

    [Fact]
    public async Task ReadAsync_AnIPhoneChat_ListsAlbums()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var file = Archive(("_chat.txt", Utf8(IPhoneLines("[19.11.26, 20:21:47] Alex: hi", "[19.11.26, 20:21:48] Ostap: hello"))));

        // Act
        await WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(file), new ExportFile("Alex.zip", TestTimeZones.Kyiv), sink,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        sink.Completed.Single().Dialog!.Data.Should().Be(ProviderData.Seconds | ProviderData.Albums | ProviderData.Formatting);
    }
}

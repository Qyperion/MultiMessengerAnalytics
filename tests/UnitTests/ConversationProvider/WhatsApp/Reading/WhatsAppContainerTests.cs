using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Reading;

public class WhatsAppContainerTests
{
    private static readonly string AndroidText = Lines(
        $"{AndroidDate}Messages and calls are end-to-end encrypted. Tap to learn more.",
        $"{AndroidDate}Alex: hi",
        $"{AndroidDate}Daria: IMG-20261119-WA0001.jpg (file attached)");

    private static readonly string TimeBeforeDateText = IPhoneLines(
        $"[14:56:01, 3/18/22] Alex: {Lrm}Messages and calls are end-to-end encrypted.",
        "[14:56:05, 3/18/22] Alex: hi");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadAsync_WebArchive_ReadsChatTextAsWeb_AndItsTitleFromTheMarkdown_InEitherOrder(bool isMarkdownFirst)
    {
        // Arrange
        (string, byte[]) text = ("chat.txt", Utf8(Lines("Messages and calls are end-to-end encrypted.", $"{WebDate}Alex: hi")));
        (string, byte[]) markdown = ("chat.md", Utf8("# WhatsApp Chat Export: Alex\nExport date: …\n"));
        var archive = isMarkdownFirst ? Archive(markdown, text) : Archive(text, markdown);

        // Act
        var chat = await ReadAsync(archive);

        // Assert
        chat.Source.Should().Be(WhatsAppSource.Web);
        chat.TextEntryName.Should().Be("chat.txt");
        chat.MarkdownTitle.Should().Be("# WhatsApp Chat Export: Alex");
        chat.Entries.Should().ContainSingle().Which.Text.Should().Be("hi");
    }

    [Fact]
    public async Task ReadAsync_AndroidArchive_TextAfterTheMedia_IsReadPastTheMedia()
    {
        // Arrange
        var archive = Archive(
            ("IMG-20261119-WA0001.jpg", new byte[300]),
            ("media/Daria.vcf", new byte[40]),
            (AndroidTextName, Utf8(AndroidText)));

        // Act
        var chat = await ReadAsync(archive);

        // Assert
        chat.Source.Should().Be(WhatsAppSource.Android);
        chat.TextEntryName.Should().Be(AndroidTextName);
        chat.Entries.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadAsync_ArchiveWithSeveralTexts_TakesTheOneItsNameTells_OverOneThatOnlyStartsWithADate()
    {
        // Arrange
        var sentInTheChat = Lines($"{AndroidDate}Somebody: an exported chat sent as a file");
        var archive = Archive(("notes.txt", Utf8(sentInTheChat)), (AndroidTextName, Utf8(AndroidText)), ("todo.txt", Utf8("buy milk\n")));

        // Act
        var chat = await ReadAsync(archive);

        // Assert
        chat.TextEntryName.Should().Be(AndroidTextName);
        chat.Entries.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadAsync_ArchiveWhoseTextOnlyStartsWithADate_ReadsItAsTheChat()
    {
        // Arrange
        var archive = Archive(("IMG-20261119-WA0001.jpg", new byte[10]), ("Чат з Alex.txt", Utf8(AndroidText)));

        // Act
        var chat = await ReadAsync(archive);

        // Assert
        chat.TextEntryName.Should().Be("Чат з Alex.txt");
        chat.Entries.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadAsync_BareText_IsReadWithoutAnArchive()
    {
        // Act
        var chat = await ReadTextAsync(AndroidText);

        // Assert
        chat.TextEntryName.Should().BeNull();
        chat.Entries.Should().HaveCount(3);
    }

    [Theory]
    [InlineData("WhatsApp Chat - Alex/_chat.txt", "_chat.txt")]
    [InlineData("Alex/WhatsApp Chat with Alex.txt", "WhatsApp Chat with Alex.txt")]
    public async Task ReadAsync_ArchivePackedAgainWithItsFolder_NamesTheTextWithoutTheFolder(string entryName, string expected)
    {
        // Act
        var chat = await ReadAsync(Archive((entryName, Utf8(AndroidText))));

        // Assert
        chat.TextEntryName.Should().Be(expected);
    }

    [Theory]
    [InlineData("chat.txt")]
    [InlineData("todo.txt")]
    public async Task ReadAsync_ArchiveWithoutATextStartingWithADate_IsNoWhatsAppExport(string textName)
    {
        // Arrange
        var archive = Archive((textName, Utf8("buy milk\nand bread\n")), ("photo.jpg", new byte[10]));

        // Act
        var reading = async () => await ReadAsync(archive);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>())
            .Which.Should().Match<WhatsAppFormatException>(ex =>
                ex.Problem == WhatsAppFormatProblem.NotWhatsAppExport && ex.Reason == FileImportRejection.UnknownContent);
    }

    [Theory]
    [InlineData("your_instagram_activity/messages/inbox/alex_1/message_1.json", "Instagram")]
    [InlineData("your_facebook_activity/messages/inbox/alex_1/message_1.json", "Facebook Messenger")]
    [InlineData("your_activity_across_facebook/messages/inbox/alex_1/message_1.json", "Facebook Messenger")]
    [InlineData("result.json", "Telegram")]
    [InlineData("main.jsonl", "Signal")]
    public async Task ReadAsync_ArchiveOfAnotherMessenger_IsTurnedDownWithItsName(string entryName, string messenger)
    {
        // Arrange
        var archive = Archive((entryName, Utf8("{}")));

        // Act
        var reading = async () => await ReadAsync(archive);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>())
            .Which.Should().Match<WhatsAppFormatException>(ex =>
                ex.Problem == WhatsAppFormatProblem.OtherMessenger && ex.Reason == FileImportRejection.OtherMessenger
                && ex.Message.EndsWith($"It is of {messenger}.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{"version":"1","backupTimeMs":"1715636551000"}""" + "\n", "Signal")]
    [InlineData("{\n \"name\": \"Alex\",\n \"type\": \"personal_chat\",\n \"messages\": []\n}\n", "Telegram")]
    public async Task ReadAsync_JsonOfAnotherMessenger_IsTurnedDownWithItsName(string text, string messenger)
    {
        // Act
        var reading = async () => await ReadTextAsync(text);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>()).Which.Message.Should().EndWith($"It is of {messenger}.");
    }

    [Fact]
    public async Task ReadAsync_FileThatIsNeitherArchiveNorText_IsOfTheWrongType()
    {
        // Act
        var reading = async () => await ReadAsync([0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02]);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>())
            .Which.Should().Match<WhatsAppFormatException>(ex => ex.Problem == WhatsAppFormatProblem.NotText && ex.Reason == FileImportRejection.WrongFileType);
    }

    [Fact]
    public async Task ReadAsync_TextWhoseFirstLinesHaveNoDate_IsNoWhatsAppExport()
    {
        // Arrange
        var text = string.Concat(Enumerable.Range(1, 11).Select(line => $"line {line}\n")) + Lines($"{AndroidDate}Alex: hi");

        // Act
        var reading = async () => await ReadTextAsync(text);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>()).Which.Problem.Should().Be(WhatsAppFormatProblem.NotWhatsAppExport);
    }

    [Fact]
    public async Task ReadAsync_TextThatWritesTheTimeBeforeTheDate_IsTurnedDownForItsLanguage()
    {
        // Act
        var reading = async () => await ReadTextAsync(TimeBeforeDateText);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>())
            .Which.Should().Match<WhatsAppFormatException>(ex =>
                ex.Problem == WhatsAppFormatProblem.TimeBeforeDate && ex.Reason == FileImportRejection.OtherLanguage);
    }

    [Fact]
    public async Task ReadAsync_ArchiveWhoseChatWritesTheTimeBeforeTheDate_IsTurnedDownForItsLanguage()
    {
        // Arrange
        var archive = Archive(("_chat.txt", Utf8(TimeBeforeDateText)), ("todo.txt", Utf8("buy milk\n")));

        // Act
        var reading = async () => await ReadAsync(archive);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>()).Which.Problem.Should().Be(WhatsAppFormatProblem.TimeBeforeDate);
    }

    [Fact]
    public async Task ReadAsync_ArchiveWithAChatAndAFileThatWritesTheTimeBeforeTheDate_ReadsTheChat()
    {
        // Arrange
        var archive = Archive(("notes.txt", Utf8(TimeBeforeDateText)), (AndroidTextName, Utf8(AndroidText)));

        // Act
        var chat = await ReadAsync(archive);

        // Assert
        chat.TextEntryName.Should().Be(AndroidTextName);
    }

    [Theory]
    [InlineData("Messages and calls are end-to-end encrypted.", "Alex: hi")]
    [InlineData("Nachrichten und Anrufe sind Ende-zu-Ende-verschlüsselt.", "- Nachrichten und Anrufe sind Ende-zu-Ende-verschlüsselt.")]
    public async Task ReadAsync_TextOfAWebArchiveAlone_IsTurnedDownForTheArchive(string notice, string line)
    {
        // Arrange
        var text = Lines(notice, WebDate + line, $"{WebDate}You: hello");

        // Act
        var reading = async () => await ReadTextAsync(text);

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>())
            .Which.Should().Match<WhatsAppFormatException>(ex =>
                ex.Problem == WhatsAppFormatProblem.WebTextWithoutArchive && ex.Reason == FileImportRejection.Unpacked);
    }

    [Fact]
    public async Task ReadAsync_BareIPhoneText_WithALineOfAWebChatPastedIntoIt_IsRead()
    {
        // Arrange
        var text = IPhoneLines($"{IPhoneDate}Alex: {Lrm}Messages and calls are end-to-end encrypted.", $"{IPhoneDate}Alex: look", $"{IPhoneDate}- You added Daria");

        // Act
        var chat = await ReadTextAsync(text);

        // Assert
        chat.Source.Should().Be(WhatsAppSource.IPhone);
        chat.Entries.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadAsync_ArchiveCutOff_IsDamaged()
    {
        // Arrange
        var photo = new byte[4000];
        new Random(1).NextBytes(photo);
        var archive = Archive((AndroidTextName, Utf8(AndroidText)), ("IMG-20261119-WA0001.jpg", photo));

        // Act
        var reading = async () => await ReadAsync(archive[..(archive.Length / 2)]);

        // Assert
        (await reading.Should().ThrowAsync<ZipFormatException>()).Which.Reason.Should().Be(FileImportRejection.Damaged);
    }
}

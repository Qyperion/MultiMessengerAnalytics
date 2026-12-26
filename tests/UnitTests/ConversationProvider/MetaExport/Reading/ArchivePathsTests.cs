using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Reading;

public class ArchivePathsTests
{
    private static readonly ArchivePaths Paths = new("inbox", "e2ee_cutover");

    [Theory]
    [InlineData("messages/inbox/pat_1001/message_1.json", "inbox", "pat_1001", 1)]
    [InlineData("your_instagram_activity/messages/inbox/pat_1001/message_12.json", "inbox", "pat_1001", 12)]
    [InlineData("your_facebook_activity/messages/e2ee_cutover/sam_2002/message_2.json", "e2ee_cutover", "sam_2002", 2)]
    public void Classify_ChatFileInABoxItWasGiven_TellsTheBoxTheFolderAndThePart(string entryName, string box, string folder, int part)
    {
        // Act
        var kind = Paths.Classify(entryName, out var file);

        // Assert
        kind.Should().Be(ArchiveEntryKind.ChatJson);
        file.Should().Be(new ChatFile(box, folder, part));
        file.Thread.Should().Be((box, folder));
    }

    [Fact]
    public void Classify_ChatFileInHtml_TellsItApartFromJson()
    {
        // Act
        var kind = Paths.Classify("your_facebook_activity/messages/inbox/pat_1001/message_1.html", out var file);

        // Assert
        kind.Should().Be(ArchiveEntryKind.ChatHtml);
        file.Folder.Should().Be("pat_1001");
    }

    [Theory]
    [InlineData("your_facebook_activity/messages/filtered_threads/pat_1001/message_1.json")]
    [InlineData("your_facebook_activity/messages/INBOX/pat_1001/message_1.json")]
    [InlineData("your_facebook_activity/messages/inbox/pat_1001/photos/1.jpg")]
    [InlineData("your_facebook_activity/messages/inbox/pat_1001/message_one.json")]
    [InlineData("your_facebook_activity/messages/inbox/message_1.json")]
    [InlineData("your_facebook_activity/messages/secret_conversations.json")]
    public void Classify_AnythingElse_IsNoChatFile(string entryName)
    {
        // Act
        var kind = Paths.Classify(entryName, out _);

        // Assert
        kind.Should().Be(ArchiveEntryKind.Other);
    }

    [Theory]
    [InlineData("patpartner_1234567890123456", "1234567890123456")]
    [InlineData("pat_partner_1234567890123456", "1234567890123456")]
    [InlineData("1234567890123456", "1234567890123456")]
    [InlineData("patpartner", null)]
    [InlineData("patpartner_", null)]
    [InlineData("patpartner_ab-12", null)]
    public void ChatIdOf_AFolderOfDigits_IsTheDigitsItsNameEndsWith(string folder, string? id)
    {
        // Act
        var chatId = ArchivePaths.ChatIdOf(folder);

        // Assert
        chatId.Should().Be(id);
    }

    [Fact]
    public void ChatIdOf_AFolderOfAnOlderExport_IsAnIdOfDigitsMadeFromTheWholeIdOfLettersAndDigits()
    {
        // Act
        var ids = new[] { "patpartner_a1b2c3d4e5", "renamed_a1b2c3d4e5", "patpartner_a1b2c3d4e6", "patpartner_x9y8z7w6v5" }
            .Select(ArchivePaths.ChatIdOf)
            .ToList();

        // Assert
        ids.Should().AllSatisfy(id => id.Should().MatchRegex("^[0-9]{19}$"));
        ids[0].Should().Be(ids[1], "a renamed chat keeps the id after its name");
        ids.Skip(1).Should().OnlyHaveUniqueItems();
    }
}

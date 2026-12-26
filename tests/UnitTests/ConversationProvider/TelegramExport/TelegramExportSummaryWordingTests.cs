using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportSummaryWordingTests
{
    [Fact]
    public void Of_CountsBotsAndSavedMessagesAmongPrivateChats()
    {
        // Arrange
        var latest = new DateTime(2026, 11, 16, 10, 0, 0, DateTimeKind.Utc);
        var summary = new ExportSummary
        {
            PrivateChats = 108,
            BotChats = 13,
            HasSavedMessages = true,
            Groups = 39,
            Channels = 4,
            Messages = 425_513,
            LatestMessageDate = latest,
            SkippedLargeGroups = 3,
            SkippedOwnMessagesGroups = 9,
            SkippedLeftChats = 61,
            SkippedServiceChats = 2,
            SkippedUnknownChats = 2,
        };

        // Act & Assert
        TelegramExportSummaryWording.Of(summary).Should().BeEquivalentTo(new FileImportSummary
        {
            PrivateChats = 122,
            Groups = 39,
            Channels = 4,
            Messages = 425_513,
            LatestMessageDate = latest,
            Skipped =
            [
                new FileImportSkip(3, "group over 100 members", "groups over 100 members", "These groups are larger than the groups this app analyzes.")
                {
                    AsOnlyChat = "This chat is a group of more than 100 members, larger than the groups this app analyzes.",
                },
                new FileImportSkip(9, "supergroup with only your messages", "supergroups with only your messages",
                    "An export made with “Only my messages” ticked holds nothing else of a group."),
                new FileImportSkip(61, "chat you left", "chats you left", "Of a chat you left, an export keeps only your own messages."),
                new FileImportSkip(2, "chat Telegram itself keeps", "chats Telegram itself keeps",
                    "In “Replies” and “Verification codes” Telegram gathers answers to your comments and codes from other services."),
                new FileImportSkip(2, "chat of an unknown kind", "chats of an unknown kind", "A chat of a kind the app does not know cannot be read."),
            ],
        });
    }
}

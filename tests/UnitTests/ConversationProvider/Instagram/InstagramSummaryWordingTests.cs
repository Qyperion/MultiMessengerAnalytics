using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Instagram;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;

public class InstagramSummaryWordingTests
{
    [Fact]
    public void Of_EverythingPassedOver_NamesChatsThenMessages_TheChatWithOneselfAmongThePrivateChats()
    {
        // Arrange
        var summary = new ExportSummary
        {
            PrivateChats = 3,
            HasSavedMessages = true,
            Groups = 1,
            Messages = 40,
            SkippedMessageRequests = 2,
            SkippedLargeGroups = 1,
            SkippedUnclearChats = 1,
            SkippedUnknownChats = 1,
            EmptyChats = 4,
            UnsentMessages = 2,
            ServiceLines = 16,
        };

        // Act
        var described = InstagramSummaryWording.Of(summary);

        // Assert
        described.Should().BeEquivalentTo(new { PrivateChats = 4, Groups = 1, Messages = 40L });
        described.Skipped.Select(skip => (skip.Count, skip.Singular, skip.Plural)).Should().Equal(
            (2, "message request", null),
            (1, "group over 100 members", "groups over 100 members"),
            (1, "chat with an unclear partner", "chats with an unclear partner"),
            (1, "chat of an unknown kind", "chats of an unknown kind"),
            (4, "chat with no messages", "chats with no messages"),
            (16, "line Instagram wrote itself", "lines Instagram wrote itself"));
        described.CutShort.Select(cut => (cut.Count, cut.Singular, cut.Plural)).Should().Equal((2, "unsent message", null));
        described.Skipped.Concat(described.CutShort).Should().OnlyContain(skip => skip.Reason.EndsWith('.'));
    }
}

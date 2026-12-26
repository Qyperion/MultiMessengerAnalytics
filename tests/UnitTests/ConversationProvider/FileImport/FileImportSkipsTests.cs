using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class FileImportSkipsTests
{
    [Fact]
    public void SummaryOf_ASummary_CountsTheChatWithOneselfAmongThePrivateChatsAndKeepsOnlyTheKindsTheFileHad()
    {
        // Arrange
        var latest = new DateTime(2026, 11, 30, 21, 4, 0, DateTimeKind.Utc);
        var summary = new ExportSummary
        {
            PrivateChats = 3,
            HasSavedMessages = true,
            Groups = 2,
            Messages = 120,
            LatestMessageDate = latest,
            IsSingleChat = true,
        };
        FileImportSkip[] skipped = [new(0, "none", null, "None."), new(2, "second", null, "Second."), new(1, "third", null, "Third.")];
        FileImportSkip[] cutShort = [new(4, "cut", null, "Cut."), new(0, "whole", null, "Whole.")];

        // Act
        var described = FileImportSkips.SummaryOf(summary, skipped, cutShort);

        // Assert
        described.Should().BeEquivalentTo(new
        {
            PrivateChats = 4,
            Groups = 2,
            Channels = 0,
            Messages = 120L,
            LatestMessageDate = (DateTime?)latest,
            IsSingleChat = true,
        });
        described.Skipped.Select(skip => skip.Singular).Should().Equal("second", "third");
        described.CutShort.Select(cut => cut.Singular).Should().Equal("cut");
    }

    [Fact]
    public void SummaryOf_NothingCutShort_LeavesCutShortEmpty()
    {
        // Act
        var described = FileImportSkips.SummaryOf(new ExportSummary { PrivateChats = 1 }, []);

        // Assert
        described.PrivateChats.Should().Be(1);
        described.Skipped.Should().BeEmpty();
        described.CutShort.Should().BeEmpty();
    }
}

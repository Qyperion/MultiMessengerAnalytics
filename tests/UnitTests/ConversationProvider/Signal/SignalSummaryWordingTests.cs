using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Signal;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

public class SignalSummaryWordingTests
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
            SkippedServiceChats = 1,
            SkippedLargeGroups = 2,
            SkippedUnknownChats = 1,
            EmptyChats = 2,
            UnsentMessages = 3,
            AdminDeletedMessages = 1,
        };

        // Act
        var described = SignalSummaryWording.Of(summary);

        // Assert
        described.Should().BeEquivalentTo(new { PrivateChats = 4, Groups = 1, Messages = 40L });
        described.Skipped.Select(skip => (skip.Count, skip.Singular, skip.Plural)).Should().Equal(
            (1, "Signal's own release notes chat", "Signal's own release notes chats"),
            (2, "group over 100 members", "groups over 100 members"),
            (1, "chat of an unknown kind", "chats of an unknown kind"),
            (2, "chat with no messages", "chats with no messages"),
            (1, "message deleted by an admin", "messages deleted by an admin"));
        described.CutShort.Select(cut => (cut.Count, cut.Singular, cut.Plural)).Should().Equal(
            (3, "message deleted for everyone", "messages deleted for everyone"));
        described.Skipped.Concat(described.CutShort).Should().OnlyContain(skip => skip.Reason.EndsWith('.'));
    }

    [Fact]
    public void Of_WhatWasKeptAsItWas_IsNoSkip_AndOnlyTheCutTextsAreSaid()
    {
        // Arrange
        var summary = new ExportSummary
        {
            PrivateChats = 1,
            Messages = 5,
            TruncatedTexts = 2,
            UnlinkedReplies = 1,
            ServiceLines = 7,
            UnknownFrames = ["futureFrame"],
            UnknownValues = ["individualCall.state=FUTURE"],
        };

        // Act
        var described = SignalSummaryWording.Of(summary);

        // Assert
        described.Skipped.Should().BeEmpty();
        described.CutShort.Select(cut => (cut.Count, cut.Singular, cut.Plural)).Should().Equal((2, "long message", null));
        described.CutShort.Should().OnlyContain(cut => cut.Reason.EndsWith('.'));
        SignalSummaryWording.Of(new ExportSummary { PrivateChats = 1, Messages = 5 }).CutShort.Should().BeEmpty();
    }
}

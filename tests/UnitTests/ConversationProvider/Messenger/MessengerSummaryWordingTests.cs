using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Messenger;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;

public class MessengerSummaryWordingTests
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
            EmptyChats = 2,
            UnsentMessages = 3,
            ServiceLines = 9,
            SeamDuplicates = 4,
        };

        // Act
        var described = MessengerSummaryWording.Of(summary);

        // Assert
        described.Should().BeEquivalentTo(new { PrivateChats = 4, Groups = 1, Messages = 40L });
        described.Skipped.Select(skip => (skip.Count, skip.Singular, skip.Plural)).Should().Equal(
            (2, "message request", null),
            (1, "group over 100 members", "groups over 100 members"),
            (1, "chat with an unclear partner", "chats with an unclear partner"),
            (1, "chat of an unknown kind", "chats of an unknown kind"),
            (2, "chat with no messages", "chats with no messages"),
            (9, "line Messenger wrote itself", "lines Messenger wrote itself"),
            (4, "repeated message", null));
        described.CutShort.Select(cut => (cut.Count, cut.Singular, cut.Plural)).Should().Equal((3, "unsent message", null));
        described.Skipped.Concat(described.CutShort).Should().OnlyContain(skip => skip.Reason.EndsWith('.'));
    }

    [Fact]
    public void Of_WhatWasKeptAsItWas_IsNoSkip()
    {
        // Arrange
        var summary = new ExportSummary
        {
            PrivateChats = 1,
            Messages = 5,
            UnknownKeys = ["messages[].callDuration"],
            UnknownMessageTypes = ["call"],
        };

        // Act
        var described = MessengerSummaryWording.Of(summary);

        // Assert
        described.Skipped.Should().BeEmpty();
    }

    [Fact]
    public void Of_AnArchiveWithNothingToImport_TellsWhatItHeld()
    {
        // Act
        var contents = MessengerSummaryWording.Of(new ExportSummary { EmptyChats = 3 });

        // Assert
        contents.Skipped.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Count = 3, Singular = "chat with no messages" });
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;

public class WhatsAppSummaryWordingTests
{
    [Fact]
    public void Of_OneChat_NamesWhatWasPassedOver_ThenWhatWasKeptWithoutBeingWhole()
    {
        // Arrange
        var summary = new ExportSummary
        {
            HasSavedMessages = true,
            Messages = 40,
            IsSingleChat = true,
            UnsentMessages = 3,
            AdminDeletedMessages = 1,
            ServiceLines = 5,
            TruncatedChats = 1,
            TruncatedTexts = 1,
            UnknownMarkerMessages = 2,
            UnknownMessageTypes = ["<Multimedia omessi>", "<Sondaggio>"],
            GuessedDateOrderChats = 1,
        };

        // Act
        var described = WhatsAppSummaryWording.Of(summary);

        // Assert
        described.Should().BeEquivalentTo(new { PrivateChats = 1, Groups = 0, Messages = 40L, IsSingleChat = true }, options => options.ExcludingMissingMembers());
        described.Skipped.Select(skip => (skip.Count, skip.Singular)).Should().Equal((1, "message deleted by an admin"), (5, "line WhatsApp wrote itself"));
        described.Skipped[1].Reason.Should().NotContain("event", "a group's events the app knows are taken, not passed over");
        described.CutShort.Select(cut => (cut.Count, cut.Singular)).Should().Equal(
            (1, "chat without its oldest messages"), (1, "message too long to read whole"), (3, "message deleted for everyone"),
            (2, "message in words the app does not know"), (1, "chat whose dates read day first and month first alike"));
        described.CutShort[0].Reason.Should().Contain("the newest 100,000 messages");
        described.CutShort[1].Reason.Should().Contain("longer than 1 MB");
        described.CutShort[3].Reason.Should().EndWith("such as “<Multimedia omessi>”.");
        described.Skipped.Concat(described.CutShort).Should().OnlyContain(skip => skip.Reason.EndsWith('.'));
    }

    [Theory]
    [InlineData(1, 1, "group whose joins and leaves the app does not read", "call the app does not read")]
    [InlineData(2, 3, "groups whose joins and leaves the app does not read", "calls the app does not read")]
    public void Of_GroupsAndCallsTheAppDoesNotRead_AreCutShort_AfterTheMessagesInUnknownWords_AmongTheLinesOfTheService(
        int groups, int calls, string groupWords, string callWords)
    {
        // Arrange
        var summary = new ExportSummary
        {
            Groups = groups,
            Messages = 40,
            IsSingleChat = true,
            ServiceLines = 6,
            UnknownMarkerMessages = 1,
            UnknownMessageTypes = ["<Щось нове сталося>"],
            GroupsWithUnreadMemberEvents = groups,
            UnreadCalls = calls,
        };

        // Act
        var described = WhatsAppSummaryWording.Of(summary);

        // Assert
        described.CutShort.Select(cut => (cut.Count, cut.Count == 1 ? cut.Singular : cut.Plural)).Should().Equal(
            (1, "message in words the app does not know"), (groups, groupWords), (calls, callWords));
        described.CutShort.Skip(1).Should().OnlyContain(cut => cut.Reason.Contains("stay among the lines WhatsApp wrote itself", StringComparison.Ordinal),
            "the lines are counted once, among those skipped");
        described.CutShort[2].Reason.Should().Be(
            "Android writes only missed calls, and WhatsApp Web calls of no kind. An iPhone writes each call with its kind and length, but the app reads them only in a language whose words for calls it knows. Such calls stay among the lines WhatsApp wrote itself.",
            "a file of any of the three may hold such calls");
    }

    [Fact]
    public void Of_WhatWasKeptAsItWas_IsNeitherSkippedNorCutShort()
    {
        // Arrange
        var summary = new ExportSummary
        {
            PrivateChats = 1,
            Messages = 5,
            UnknownValues = ["half-day=vorm."],
        };

        // Act
        var described = WhatsAppSummaryWording.Of(summary);

        // Assert
        described.Skipped.Should().BeEmpty();
        described.CutShort.Should().BeEmpty();
    }
}

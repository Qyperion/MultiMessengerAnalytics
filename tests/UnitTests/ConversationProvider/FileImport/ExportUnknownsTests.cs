using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportUnknownsTests
{
    [Fact]
    public void Of_FilesTheReaderKnewWhole_IsNothing()
    {
        // Act & Assert
        ExportUnknowns.Of([new ExportSummary { Messages = 5, ServiceLines = 2 }, new ExportSummary()]).Should().BeNull();
    }

    [Fact]
    public void Of_WhatTheFilesHeldUnknown_NamesEachKindOnce_InOneLine()
    {
        // Arrange
        ExportSummary[] files =
        [
            new() { UnknownChatTypes = ["supergroup"], UnknownKeys = ["message.mood"] },
            new() { UnknownKeys = ["message.mood", "chat.theme"], UnknownFrames = ["stickerPack"], UnknownValues = ["individualCall.state=5"] },
        ];

        // Act
        var unknown = ExportUnknowns.Of(files);

        // Assert
        unknown.Should().Be("chat types supergroup; keys message.mood, chat.theme; frames stickerPack; values individualCall.state=5");
    }
}

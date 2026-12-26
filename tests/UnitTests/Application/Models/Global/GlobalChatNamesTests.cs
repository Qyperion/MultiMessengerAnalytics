using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalChatNamesTests
{
    private static ChatSummary Chat(string dialogId, string name, int messages) =>
        Summaries.Chat(dialogId, messages) with { Name = name };

    private static string[] NamesByDialogId(GlobalAnalysisResult result, params string[] dialogIds)
    {
        var names = new GlobalChatNames(result);
        return [.. dialogIds.Select(id => names.Of(result.ChatRows.Single(row => row.Summary.DialogId == id)))];
    }

    [Fact]
    public void Of_NumbersNamesakesFromTheBusiestDown()
    {
        // Arrange
        var result = Summaries.Result(Chat("small", "Alex", 10), Chat("big", "Alex", 100), Chat("mid", "Alex", 40), Chat("other", "Bob", 70));

        // Act
        var names = NamesByDialogId(result, "big", "mid", "small", "other");

        // Assert
        names.Should().Equal("Alex", "Alex 2", "Alex 3", "Bob");
    }

    [Fact]
    public void OverBothScopes_AChatKeepsTheNameItHasOnItsOwn()
    {
        // Arrange
        ChatSummary[] chats = [Chat("small", "Alex", 10), Chat("big", "Alex", 100)];
        ChatSummary[] groups = [Chat("team", "Alex", 500) with { DialogKind = DialogKind.Group }];

        // Act
        var both = new GlobalChatNames([.. groups, .. chats]);
        var alone = new GlobalChatNames(Summaries.Result(chats));

        // Assert
        chats.Select(both.Of).Should().Equal("Alex 2", "Alex");
        chats.Select(alone.Of).Should().Equal("Alex 2", "Alex");
        both.Of(groups[0]).Should().Be("Alex");
    }

    [Fact]
    public void Of_NeverNumbersANamesakeIntoAnotherChatsOwnName()
    {
        // Arrange
        var result = Summaries.Result(Chat("first", "Alex", 100), Chat("second", "Alex", 50), Chat("named", "Alex 2", 10));

        // Act
        var names = NamesByDialogId(result, "first", "second", "named");

        // Assert
        names.Should().Equal("Alex", "Alex 3", "Alex 2");
    }

    [Fact]
    public void Of_AChatRef_GoesByTheNameOfItsRankedChat_OrItsStoredNameWhenNotRanked()
    {
        // Arrange
        var result = Summaries.Result(Chat("first", "Alex", 100), Chat("second", "Alex", 50));
        var names = new GlobalChatNames(result);
        var second = result.ChatRows.Single(row => row.Summary.DialogId == "second").Summary;

        // Act & Assert
        names.Of(GlobalChatRef.Of(second)).Should().Be("Alex 2");
        names.Of(new GlobalChatRef { Name = "Alex", DialogId = "gone" }).Should().Be("Alex");
    }
}

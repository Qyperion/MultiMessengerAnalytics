using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.MessagesSearching;

public class SearchNounTests
{
    [Fact]
    public void Message_KeepsTheChatWording()
    {
        // Act
        var noun = SearchNoun.Message;

        // Assert
        noun.AuthorsLabel.Should().Be("Sender");
        noun.AuthorsPlaceholder.Should().Be("Any sender");
        noun.SenderTitle.Should().Be("Sender");
        noun.MinLengthLabel.Should().Be("Min message length, chars");
        noun.MaxLengthLabel.Should().Be("Max message length, chars");
        noun.SearchButton.Should().Be("Search messages");
        noun.NotFound.Should().Be("No messages match these filters.");
        noun.Prompt.Should().Be("Pick filters and press Search messages. An empty field does not filter.");
    }

    [Fact]
    public void Post_WordsTheFormForAChannel()
    {
        // Act
        var noun = SearchNoun.Post;

        // Assert
        noun.AuthorsLabel.Should().Be("Author");
        noun.AuthorsPlaceholder.Should().Be("Any author");
        noun.SenderTitle.Should().Be("Author");
        noun.MinLengthLabel.Should().Be("Min post length, chars");
        noun.MaxLengthLabel.Should().Be("Max post length, chars");
        noun.SearchButton.Should().Be("Search posts");
        noun.NotFound.Should().Be("No posts match these filters.");
        noun.Prompt.Should().Be("Pick filters and press Search posts. An empty field does not filter.");
    }

    [Fact]
    public void Call_WordsTheFormForCalls()
    {
        // Act
        var noun = SearchNoun.Call;

        // Assert
        noun.AuthorsLabel.Should().Be("Sender");
        noun.SenderTitle.Should().Be("Sender");
        noun.SearchButton.Should().Be("Search calls");
        noun.NotFound.Should().Be("No calls match these filters.");
        noun.Prompt.Should().Be("Pick filters and press Search calls. An empty field does not filter.");
    }
}

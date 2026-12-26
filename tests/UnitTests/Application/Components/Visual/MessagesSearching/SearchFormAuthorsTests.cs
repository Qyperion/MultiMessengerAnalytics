using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class SearchFormAuthorsTests
{
    private static readonly List<SearchAuthor> Members = [new("u1", "Ann")];

    [Fact]
    public void AChannelsEmptyAuthorList_LeavesTheFieldOutOfTheForm()
    {
        // Arrange & Act & Assert
        new Shell([]).Shows.Should().BeFalse();
    }

    [Fact]
    public void AChatsMembers_KeepTheFieldInTheForm()
    {
        // Arrange & Act & Assert
        new Shell(Members).Shows.Should().BeTrue();
    }

    private sealed class Shell : SearchFormShellComponent
    {
        public Shell(List<SearchAuthor> authors) => Authors = authors;

        public bool Shows => ShowAuthors;
    }
}

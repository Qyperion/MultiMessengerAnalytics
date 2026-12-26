using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Dialogs;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class MemberSearchTests
{
    [Fact]
    public async Task AStaleParentMember_DoesNotUndoThePick_ButAParentResetDoes()
    {
        // Arrange
        var search = new SearchProbe();
        search.ReceiveMember(null);

        // Act
        await search.Pick("42");
        search.ReceiveMember(null);
        var afterStaleRender = search.Shown;

        search.ReceiveMember("42");
        search.ReceiveMember(null);

        // Assert
        afterStaleRender.Should().Be("42");
        search.Shown.Should().BeNull();
    }

    [Fact]
    public async Task APick_TellsTheParent()
    {
        // Arrange
        string? told = null;
        var search = new SearchProbe();
        search.ReceiveMember(null, member => told = member);

        // Act
        await search.Pick("42");

        // Assert
        told.Should().Be("42");
    }

    private sealed class SearchProbe : MemberSearchComponent
    {
        public string? Shown => SelectedMemberId;

        public void ReceiveMember(string? memberId, Action<string?>? onChanged = null)
        {
            MemberId = memberId;
            if (onChanged is not null)
                MemberIdChanged = new Microsoft.AspNetCore.Components.EventCallback<string?>(null, onChanged);
            OnParametersSet();
        }

        public Task Pick(string memberId) => OnPicked(memberId);
    }
}

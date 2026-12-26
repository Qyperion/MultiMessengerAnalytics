using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class ViewModeRowTests
{
    [Fact]
    public async Task AChoice_IsHandledByTheRow_SoTheRowHandsItsGroupTheViewThatStands()
    {
        // Arrange
        bool? asked = null;
        var row = new TestRow(EventCallback.Factory.Create<bool>(this, (bool simple) => asked = simple));
        var choose = (EventCallback<bool>)RenderTrees.ParametersOf<RadioGroup<bool>>(row.Markup).Single()["ValueChanged"];

        // Act
        await choose.InvokeAsync(true);

        // Assert
        asked.Should().BeTrue();
        row.HandledEvents.Should().Be(1);
    }

    [Fact]
    public async Task AChoice_IsShownWhileItIsSaved_AndGivesWayToTheSavedViewWhenTheSaveFails()
    {
        // Arrange
        var saving = new TaskCompletionSource();
        var row = new TestRow(EventCallback.Factory.Create<bool>(this, (bool _) => saving.Task));
        var choose = (EventCallback<bool>)RenderTrees.ParametersOf<RadioGroup<bool>>(row.Markup).Single()["ValueChanged"];

        // Act
        var choice = choose.InvokeAsync(true);
        await Task.Yield();
        var shownWhileSaving = row.ShownValue;
        saving.SetResult();
        await choice;

        // Assert
        shownWhileSaving.Should().BeTrue();
        row.ShownValue.Should().BeFalse();
    }

    private sealed class TestRow : ViewModeRow, IHandleEvent
    {
        public TestRow(EventCallback<bool> isSimpleViewChanged) => IsSimpleViewChanged = isSimpleViewChanged;

        public RenderFragment Markup => BuildRenderTree;

        public bool ShownValue => (bool)RenderTrees.ParametersOf<RadioGroup<bool>>(Markup).Single()["Value"];

        public int HandledEvents { get; private set; }

        Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem item, object? arg)
        {
            HandledEvents++;
            return item.InvokeAsync(arg);
        }
    }
}

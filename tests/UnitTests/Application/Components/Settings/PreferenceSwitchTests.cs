using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class PreferenceSwitchTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSwitch_StandsAtTheGivenValue_AndIsNotTurnedByTheClickItself(bool value)
    {
        // Arrange
        var component = new TestPreferenceSwitch(value);

        // Act
        var parameters = RenderTrees.ParametersOf<Switch>(component.Markup).Single();

        // Assert
        parameters["Control"].Should().Be(true);
        parameters["Value"].Should().Be(value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AClick_AsksForTheOtherPosition(bool value)
    {
        // Arrange
        bool? asked = null;
        var component = new TestPreferenceSwitch(value, EventCallback.Factory.Create<bool>(this, (bool next) => asked = next));
        var click = (EventCallback)RenderTrees.ParametersOf<Switch>(component.Markup).Single()["OnClick"];

        // Act
        await click.InvokeAsync();

        // Assert
        asked.Should().Be(!value);
    }

    private sealed class TestPreferenceSwitch : PreferenceSwitch, IHandleEvent
    {
        public TestPreferenceSwitch(bool value, EventCallback<bool> valueChanged = default)
        {
            Value = value;
            ValueChanged = valueChanged;
        }

        public RenderFragment Markup => BuildRenderTree;

        Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem item, object? arg) => item.InvokeAsync(arg);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class MemberPickerTests
{
    private static readonly IReadOnlyList<MemberOption> Options = [new("1", "Ann (9)"), new("2", "Bob (4)")];

    [Fact]
    public async Task AStaleParentValue_DoesNotUndoThePick_ButAParentChangeDoes()
    {
        // Arrange
        var picker = new PickerProbe();
        picker.ReceiveValue("1");

        // Act
        await picker.Pick("2");
        picker.ReceiveValue("1");
        var afterStaleRender = picker.Shown;

        picker.ReceiveValue("2");
        picker.ReceiveValue("1");

        // Assert
        afterStaleRender.Should().Be("2");
        picker.Shown.Should().Be("1");
    }

    [Fact]
    public void Width_IsWrittenInvariantly()
    {
        // Arrange
        var picker = new PickerProbe(widthPx: 320);

        // Act & Assert
        picker.Style.Should().Be("width: 320px;");
    }

    private sealed class PickerProbe : MemberPickerComponent
    {
        public PickerProbe(int widthPx = 360)
        {
            Options = MemberPickerTests.Options;
            WidthPx = widthPx;
        }

        public string? Shown => SelectedId;

        public string Style => SelectStyle;

        public void ReceiveValue(string? value)
        {
            Value = value;
            OnParametersSet();
        }

        public Task Pick(string memberId) => OnPicked(memberId);
    }
}

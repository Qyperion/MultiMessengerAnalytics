using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Settings;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class StatisticsSettingInputTests
{
    [Fact]
    public async Task ArrowSteps_SaveOnce_TheLastValue()
    {
        var input = new TestInput(saved: 60);

        input.Step(61);
        input.Step(62);
        input.Step(61);
        await input.PauseEnds();
        await input.PauseEnds();

        input.Saved.Should().Equal(61);
        input.Shown.Should().Be(61);
    }

    [Fact]
    public async Task AnEditWhoseSaveFails_GivesWayToTheSavedValue()
    {
        var input = new TestInput(saved: 60, saves: false);

        input.Step(61);
        await input.PauseEnds();

        input.Saved.Should().Equal(61);
        input.Shown.Should().Be(60);
    }

    [Fact]
    public async Task APauseWithoutAnEdit_SavesNothing()
    {
        var input = new TestInput(saved: 60);

        await input.PauseEnds();

        input.Saved.Should().BeEmpty();
    }

    [Fact]
    public void LeavingThePageWithinThePause_SavesTheEditTheFieldShows()
    {
        var input = new TestInput(saved: 60);
        input.Step(61);

        input.Dispose();

        input.Saved.Should().Equal(61);
    }

    [Fact]
    public void AValueResetOutsideTheField_ReplacesItsEdit()
    {
        var input = new TestInput(saved: 47);
        input.Step(48);

        input.ReceiveSaved(60);
        input.Dispose();

        input.Shown.Should().Be(60);
        input.Saved.Should().BeEmpty();
    }

    [Theory]
    [InlineData(int.MaxValue, 365)]
    [InlineData(365, 365)]
    [InlineData(0, 1)]
    public async Task ANumberOutsideTheBounds_IsSavedAsTheNearestBound(int typed, int saved)
    {
        var input = new TestInput(saved: 90, max: 365);

        input.Step(typed);
        await input.PauseEnds();

        input.Saved.Should().Equal(saved);
        input.Shown.Should().Be(saved);
    }

    [Fact]
    public async Task ANumberSavedBeyondTheBound_ShowsTheBound_AndIsNotSavedAnew()
    {
        var input = new TestInput(saved: 90, max: 365);

        input.ReceiveSaved(999_999);
        await input.PauseEnds();

        input.Shown.Should().Be(365);
        input.Saved.Should().BeEmpty();
    }

    [Theory]
    [InlineData("messages", "--setting-unit-chars: 8")]
    [InlineData("h", "--setting-unit-chars: 1")]
    [InlineData(null, null)]
    public void TheNumber_KeepsClearOfItsUnit(string? unit, string? style)
    {
        var input = new TestInput(saved: 3, unit);

        input.GetUnitStyle().Should().Be(style);
    }

    private sealed class TestInput : StatisticsSettingInputComponent
    {
        public TestInput(int saved, string? unit = null, bool saves = true, int max = int.MaxValue)
        {
            Max = max;
            Unit = unit;
            ValueChanged = new EventCallback<int>(null, (Action<int>)(value =>
            {
                Saved.Add(value);
                if (saves)
                    ReceiveSaved(value);
            }));
            ReceiveSaved(saved);
        }

        public List<int> Saved { get; } = [];

        public int Shown => ShownValue;

        public void ReceiveSaved(int saved)
        {
            Value = saved;
            OnParametersSet();
        }

        public void Step(int value) => OnEdited(value);

        public string? GetUnitStyle() => UnitStyle;

        public Task PauseEnds() => SaveEdit();
    }
}

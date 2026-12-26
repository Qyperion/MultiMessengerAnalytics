using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class MemberScopePickerTests
{
    [Fact]
    public void BuildGroupOptions_PutsAllFirst_ThenEveryMemberBusiestFirst()
    {
        // Arrange
        var stats = Analyses.Group(14);
        var expectedIds = stats.UsersStatistics
            .Where(user => user.User != null)
            .OrderByDescending(user => user.CountStatistics.MessagesCount)
            .Select(GroupPresentationContext.ResolveMemberId);

        // Act
        var options = MemberScopePickerComponent.BuildGroupOptions(stats);

        // Assert
        options[0].Should().Be(new MemberOption(MemberScopePickerComponent.AllMembersKey, "All"));
        options.Skip(1).Select(option => option.Id).Should().Equal(expectedIds);
    }

    [Fact]
    public void BuildGroupOptions_LabelsAMemberWithNameAndMessageCount()
    {
        // Arrange
        var stats = Analyses.Group(6);
        var busiest = stats.UsersStatistics
            .Where(user => user.User != null)
            .MaxBy(user => user.CountStatistics.MessagesCount)!;

        // Act
        var options = MemberScopePickerComponent.BuildGroupOptions(stats);

        // Assert
        options[1].Label.Should().StartWith(GroupPresentationContext.ResolveMemberName(busiest))
            .And.EndWith($"({NumberFormat.Integer(busiest.CountStatistics.MessagesCount)})");
    }

    [Fact]
    public void ToMemberId_MapsTheAllKeyToTheAggregateScope_AndPassesMemberIdsThrough()
    {
        // Act & Assert
        MemberScopePickerComponent.ToMemberId(MemberScopePickerComponent.AllMembersKey).Should().BeNull();
        MemberScopePickerComponent.ToMemberId("123").Should().Be("123");
    }

    [Fact]
    public async Task AStaleParentValue_DoesNotUndoTheChoice_ButAParentResetDoes()
    {
        // Arrange
        var statistics = Analyses.Group(6);
        var picker = new PickerProbe();
        picker.ReceiveParameters(statistics, value: null);

        // Act
        await picker.Choose("42");
        picker.ReceiveParameters(statistics, value: null);
        var afterStaleRender = picker.Key;

        picker.ReceiveParameters(statistics, value: "42");
        picker.ReceiveParameters(statistics, value: null);

        // Assert
        afterStaleRender.Should().Be("42");
        picker.Key.Should().Be(MemberScopePickerComponent.AllMembersKey);
    }

    [Fact]
    public async Task ANewDialog_AdoptsTheParentValue_EvenIfItLooksUnchanged()
    {
        // Arrange
        var picker = new PickerProbe();
        picker.ReceiveParameters(Analyses.Group(6), value: null);
        await picker.Choose("42");

        // Act
        picker.ReceiveParameters(Analyses.Group(6), value: null);

        // Assert
        picker.Key.Should().Be(MemberScopePickerComponent.AllMembersKey);
    }

    private sealed class PickerProbe : MemberScopePickerComponent
    {
        public string Key => SelectedKey;

        public void ReceiveParameters(DialogAnalysisResult statistics, string? value)
        {
            Statistics = statistics;
            Value = value;
            OnParametersSet();
        }

        public Task Choose(string key) => OnGroupKeyChanged(key);
    }
}

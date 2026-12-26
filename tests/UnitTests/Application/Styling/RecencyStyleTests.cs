using AntDesign;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Styling;

public class RecencyStyleTests
{
    [Fact]
    public void Dormant_IsANeutralGray_NeverRed()
    {
        // Act & Assert
        RecencyStyle.TagColor(RecencyClass.Dormant).Should().Be(TagColor.Default);
        new[] { "#f5222d", "#ff4d4f", "#cf1322" }.Should().NotContain(RecencyStyle.ChartColor(RecencyClass.Dormant));
    }

    [Fact]
    public void DormantOnAChart_StaysApartFromTheOthersGray()
    {
        // Act & Assert
        RecencyStyle.ChartColor(RecencyClass.Dormant).Should().NotBe(UserColorsPalette.Others);
    }

    [Fact]
    public void EveryRecency_HasItsOwnLabelAndColors()
    {
        // Arrange
        var all = Enum.GetValues<RecencyClass>();

        // Act & Assert
        all.Select(RecencyStyle.Label).Should().OnlyHaveUniqueItems();
        all.Select(RecencyStyle.ChartColor).Should().OnlyHaveUniqueItems();
        all.Select(RecencyStyle.TagColor).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Left_StandsApartFromEveryRecency_AndFromTheSilentMembers()
    {
        // Arrange
        var all = Enum.GetValues<RecencyClass>();

        // Act & Assert
        all.Select(RecencyStyle.Label).Should().NotContain(RecencyStyle.LeftLabel);
        all.Select(RecencyStyle.ChartColor).Append(UserColorsPalette.Others).Should().NotContain(RecencyStyle.LeftColor);
        all.Select(RecencyStyle.TagColor).Should().NotContain(RecencyStyle.LeftTagColor);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class ScoutingProgressPanelTests
{
    [Fact]
    public void IsShown_OnceEveryCountAndPhotoHasLoaded_IsFalse()
    {
        // Arrange
        var progress = new ScoutingProgress(Total: 109, CountsLoaded: 109, PhotosLoaded: 109, IsActive: false);

        // Act
        var isShown = ScoutingProgressPanelComponent.IsShown(progress);

        // Assert
        isShown.Should().BeFalse();
    }

    [Theory]
    [InlineData(57, 109, true, 0)]
    [InlineData(109, 109, true, 0)]
    [InlineData(100, 109, false, 0)]
    [InlineData(109, 100, false, 0)]
    [InlineData(109, 107, false, 2)]
    public void IsShown_WhileLoadingOrWithSomethingUnavailable_IsTrue(int countsLoaded, int photosLoaded, bool isActive, int photosFailed)
    {
        // Arrange
        var progress = new ScoutingProgress(Total: 109, countsLoaded, photosLoaded, isActive, photosFailed);

        // Act
        var isShown = ScoutingProgressPanelComponent.IsShown(progress);

        // Assert
        isShown.Should().BeTrue();
    }
}

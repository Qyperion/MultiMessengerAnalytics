using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class GenerateUserAvatarStepTests
{
    [Fact]
    public void Run_WithRecipient_GeneratesAndSetsAvatar()
    {
        // Arrange
        var generator = new StubAvatarGenerator { Avatar = "data:image/png;base64,xxx" };
        var user = WorkflowTestFactory.User("user-1");
        var step = new GenerateUserAvatarStep(generator) { User = user };

        // Act
        var result = step.Run(new FakeStepExecutionContext());

        // Assert
        result.Should().NotBeNull();
        generator.Called.Should().BeTrue();
        user.Photo?.PhotoSrc.Should().Be("data:image/png;base64,xxx");
    }

    [Fact]
    public void Run_ForGroupWithNullUser_SkipsGenerationWithoutThrowing()
    {
        // A group feeds a null User (no recipient).

        // Arrange
        var generator = new StubAvatarGenerator();
        var step = new GenerateUserAvatarStep(generator) { User = null! };

        // Act
        var act = () => step.Run(new FakeStepExecutionContext());

        // Assert
        act.Should().NotThrow();
        generator.Called.Should().BeFalse();
    }
}

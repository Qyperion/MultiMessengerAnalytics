using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.Hosting.Extensions;

using WorkflowCore.Interface;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

// WorkflowCore builds an unregistered step body only through a parameterless constructor; a body with dependencies is
// never built and its step silently retries, so every such body has to be in the shared step list.
public class WorkflowStepRegistrationTests
{
    [Fact]
    public void AddWorkflowSteps_RegistersEveryStepBodyWithConstructorDependencies()
    {
        // Arrange
        var bodiesWithDependencies = typeof(GenerateUserAvatarStep).Assembly.GetTypes()
            .Where(type => typeof(IStepBody).IsAssignableFrom(type) && type is { IsAbstract: false, IsGenericTypeDefinition: false })
            .Where(type => type.GetConstructor(Type.EmptyTypes) is null)
            .ToArray();

        // Act
        var registered = new ServiceCollection().AddWorkflowSteps().Select(descriptor => descriptor.ServiceType);

        // Assert
        bodiesWithDependencies.Should().NotBeEmpty();
        registered.Should().Contain(bodiesWithDependencies);
    }
}

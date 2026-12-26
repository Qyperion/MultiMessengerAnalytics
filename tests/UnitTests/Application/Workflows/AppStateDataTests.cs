using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;

using WorkflowCore.Interface;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class AppStateDataTests
{
    [Fact]
    public void EveryWorkflowsData_CarriesTheAppState()
    {
        // Arrange
        var dataTypes = typeof(DialogLoadingWorkflow).Assembly.GetTypes()
            .SelectMany(type => type.GetInterfaces())
            .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IWorkflow<>))
            .Select(contract => contract.GetGenericArguments()[0])
            .Distinct()
            .ToArray();

        // Assert
        dataTypes.Should().NotBeEmpty();
        dataTypes.Should().AllSatisfy(type => type.Should().BeAssignableTo<IAppStateData>(
            "the step caching middleware reads the session's cache only from Data that carries the app state"));
    }
}

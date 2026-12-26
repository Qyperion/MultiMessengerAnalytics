using Xunit.Sdk;
using Xunit.v3;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>Runs a class's tests in the order of their method names. xUnit's own order is stable on one machine but
/// differs from one machine to another.</summary>
public sealed class MethodNameOrder : ITestMethodOrderer
{
    public IReadOnlyCollection<TTestMethod?> OrderTestMethods<TTestMethod>(IReadOnlyCollection<TTestMethod?> testMethods)
        where TTestMethod : notnull, ITestMethod =>
        [.. testMethods.OrderBy(testMethod => testMethod?.MethodName, StringComparer.Ordinal)];
}

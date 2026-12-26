namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A browser test starts the app's host and a browser, so a plain test run leaves it out: it runs only where
/// the environment turns it on.</summary>
public static class E2ESwitch
{
    public const string Variable = "E2E";

    public const string SkipReason =
        "A browser test runs only with E2E=1 in the environment, after a build of the solution: run scripts/e2e.sh.";

    public static bool IsOn => string.Equals(Environment.GetEnvironmentVariable(Variable), "1", StringComparison.Ordinal);
}

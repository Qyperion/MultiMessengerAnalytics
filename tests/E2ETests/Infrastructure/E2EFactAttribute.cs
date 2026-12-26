using System.Runtime.CompilerServices;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A test skipped unless <see cref="E2ESwitch"/> is on. The test class and its fixtures are still made for a
/// skipped test, so they start nothing while the switch is off.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2EFactAttribute : FactAttribute
{
    public E2EFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        Skip = E2ESwitch.SkipReason;
        SkipType = typeof(E2ESwitch);
        SkipUnless = nameof(E2ESwitch.IsOn);
    }
}

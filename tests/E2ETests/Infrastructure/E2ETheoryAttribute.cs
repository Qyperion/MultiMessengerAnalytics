using System.Runtime.CompilerServices;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A theory skipped unless <see cref="E2ESwitch"/> is on, as <see cref="E2EFactAttribute"/> is for a fact.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class E2ETheoryAttribute : TheoryAttribute
{
    public E2ETheoryAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        Skip = E2ESwitch.SkipReason;
        SkipType = typeof(E2ESwitch);
        SkipUnless = nameof(E2ESwitch.IsOn);
    }
}

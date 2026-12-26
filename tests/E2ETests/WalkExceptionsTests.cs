using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests;

public class WalkExceptionsTests
{
    private static readonly string[] KnownInvariants =
    [
        Invariant.Console, Invariant.Network, Invariant.Server, Invariant.Circuit, Invariant.Charts, Invariant.Text,
        Invariant.Content, Invariant.Layout, Invariant.Address, Invariant.Tabs,
    ];

    [Fact]
    public void EveryException_NamesItsWalk_AKnownInvariant_AndAReason()
    {
        // Act
        var malformed = WalkExceptions.All
            .Where(exception => string.IsNullOrWhiteSpace(exception.Scope) || !KnownInvariants.Contains(exception.Invariant) || string.IsNullOrWhiteSpace(exception.Reason))
            .ToList();

        // Assert
        Assert.Empty(malformed);
    }
}

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>A violation the walk lets pass, for a reason a reader can check. One that no longer fires fails the walk of
/// its scope, so the list never outlives what it excuses.</summary>
/// <param name="Scope">The walk it belongs to: <see cref="PageCheck"/>'s scope.</param>
/// <param name="Invariant">One of <see cref="Invariants.Invariant"/>.</param>
/// <param name="Where">A pattern of the place, matched against <see cref="Violation.Where"/>.</param>
/// <param name="Detail">A pattern of what was seen, matched against <see cref="Violation.Detail"/>.</param>
/// <param name="Reason">One sentence: why it is let pass; a defect is told in words.</param>
public sealed record WalkException(string Scope, string Invariant, string Where, string Detail, string Reason)
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    public string Reason { get; } = string.IsNullOrWhiteSpace(Reason)
        ? throw new ArgumentException("A walk exception says why it is let pass.", nameof(Reason))
        : Reason;

    public bool Excuses(Violation violation)
    {
        ArgumentNullException.ThrowIfNull(violation);

        return violation.Invariant == Invariant
               && Regex.IsMatch(violation.Where, Where, RegexOptions.None, MatchTimeout)
               && Regex.IsMatch(violation.Detail, Detail, RegexOptions.None, MatchTimeout);
    }

    public override string ToString() => $"{Scope} [{Invariant}] {Where} / {Detail} — {Reason}";
}

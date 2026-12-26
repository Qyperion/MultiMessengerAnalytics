namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

internal interface IAllowed<in TFinding>
{
    bool Excuses(TFinding finding);
}

/// <summary>The findings a guard lets through, each entry with its reason. A finding no entry excuses fails the guard,
/// and so does an entry that no longer excuses any finding: it is stale.</summary>
internal sealed class Allowlist<TEntry, TFinding>(params IReadOnlyList<TEntry> entries)
    where TEntry : IAllowed<TFinding>
    where TFinding : notnull
{
    public IReadOnlyList<TEntry> Entries => entries;

    public IEnumerable<string> Unexcused(IEnumerable<TFinding> findings) =>
        findings.Where(finding => !entries.Any(entry => entry.Excuses(finding))).Select(finding => finding.ToString() ?? string.Empty);

    public IEnumerable<TEntry> Stale(IEnumerable<TFinding> findings)
    {
        var found = findings.ToList();
        return entries.Where(entry => !found.Any(entry.Excuses));
    }
}

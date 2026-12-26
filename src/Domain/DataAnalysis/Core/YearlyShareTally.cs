namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <param name="Share">0..1 of the year's messages; null below the floor the share was counted with.</param>
public sealed record YearShare(int Year, double? Share);

/// <summary>Per calendar year, the messages and those of them that carry a habit.</summary>
/// <param name="minMessages">The fewest messages a share stands on; under it the share is null.</param>
internal sealed class YearlyShareTally(int minMessages)
{
    private readonly SortedDictionary<int, (int Messages, int Carrying)> _years = [];

    public void Add(DateTime date, bool carries)
    {
        var tally = _years.GetValueOrDefault(date.Year);
        _years[date.Year] = (tally.Messages + 1, tally.Carrying + (carries ? 1 : 0));
    }

    public double? ShareOf(int carrying, int messages) => messages >= minMessages ? (double)carrying / messages : null;

    /// <returns>Calendar years with a message, ascending.</returns>
    public IReadOnlyList<YearShare> Years() =>
        [.. _years.Select(entry => new YearShare(entry.Key, ShareOf(entry.Value.Carrying, entry.Value.Messages)))];
}

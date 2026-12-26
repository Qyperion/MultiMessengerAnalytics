using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The rows of the Settings table of zone periods, as they are being edited.</summary>
public sealed class ZonePeriodChoices(IEnumerable<ZonePeriod> saved)
{
    private readonly List<ZonePeriodChoice> _rows = [.. saved.Select(ZonePeriodChoice.Of)];

    public IReadOnlyList<ZonePeriodChoice> Rows => _rows;

    public void Add() => _rows.Add(new ZonePeriodChoice());

    public void Remove(ZonePeriodChoice row) => _rows.Remove(row);

    /// <summary>Tells each row what is wrong with it, a later row answering for a clash with an earlier one.</summary>
    /// <returns>What to save: the finished rows, a row still without its days or its zone left out. <see langword="null"/>
    /// while any row has a problem.</returns>
    public IReadOnlyList<ZonePeriod>? Check()
    {
        var periods = new List<ZonePeriod>();
        foreach (var row in _rows)
        {
            var period = row.ToPeriod();
            row.Problem = period switch
            {
                null => null,
                { EndsBeforeItStarts: true } => "The first day is later than the last one. Not saved until that is fixed.",
                _ when periods.Find(period.Overlaps) is { } taken =>
                    $"Overlaps {DateFormat.Day(taken.FirstDay)} – {DateFormat.Day(taken.LastDay)}. Not saved until the periods stop overlapping.",
                _ => null,
            };

            if (period is not null && row.Problem is null)
                periods.Add(period);
        }

        return _rows.TrueForAll(row => row.Problem is null) ? periods : null;
    }
}

public sealed class ZonePeriodChoice
{
    /// <summary><see langword="null"/> until both days are picked.</summary>
    public DateTime?[]? Days { get; set; }

    public string? TimeZoneId { get; set; }

    public string? Problem { get; set; }

    public static ZonePeriodChoice Of(ZonePeriod period) => new()
    {
        Days = [period.FirstDay.ToDateTime(TimeOnly.MinValue), period.LastDay.ToDateTime(TimeOnly.MinValue)],
        TimeZoneId = period.Zone.Id,
    };

    /// <returns><see langword="null"/> while the days or the zone are still to be picked.</returns>
    public ZonePeriod? ToPeriod() =>
        Days is [{ } first, { } last] && TimeZoneId is { } id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            ? new ZonePeriod(DateOnly.FromDateTime(first), DateOnly.FromDateTime(last), zone)
            : null;
}

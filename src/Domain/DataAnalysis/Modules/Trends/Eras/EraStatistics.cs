using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

/// <summary>The history week by week, cut into eras on request: the cut is cheap and depends on how sensitive the
/// reader wants it.</summary>
public sealed class EraStatistics
{
    private readonly IReadOnlyList<EraPeriod> _periods;

    /// <summary>The measures the eras are cut by: a chat of two weighs its two sides, a group counts its authors, and a
    /// chat of one author has only its pace and its length.</summary>
    public IReadOnlyList<EraDimension> Dimensions { get; }

    /// <summary>Whose share <see cref="EraDimension.Balance"/> and <see cref="EraDimension.Initiative"/> are: the first
    /// participant of the analysis, as on every other tab.</summary>
    public string? FirstParticipantId { get; }

    public EraStatistics(
        DialogAnalysisContext context, IReadOnlyCollection<User> users, IReadOnlyList<DialogSession> sessions, DialogKind kind)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(sessions);

        var userIds = users.ToAttributableUserIds();
        Dimensions = userIds.Count switch
        {
            < 2 => [EraDimension.Volume, EraDimension.MessageLength],
            2 when kind == DialogKind.Private =>
                [EraDimension.Volume, EraDimension.Balance, EraDimension.ReplyTime, EraDimension.Initiative, EraDimension.MessageLength],
            _ => [EraDimension.Volume, EraDimension.ActiveMembers, EraDimension.ReplyTime, EraDimension.MessageLength],
        };

        if (Dimensions.Contains(EraDimension.Balance))
            FirstParticipantId = userIds[0];

        _periods = EraSeriesBuilder.Build(context, sessions, FirstParticipantId);
    }

    /// <param name="penaltyFactor">1 is the BIC price of a change; more leaves fewer eras.</param>
    /// <param name="covered">The days the shown messages cover: the series then holds the weeks that lie whole inside
    /// them, so a week cut by their first day or by their end — the week still running — is left out, and the silent
    /// weeks after the last message up to their end are part of the history. Without it the series runs from the first
    /// message's week to the last one's.</param>
    public EraAnalysis Analyze(double penaltyFactor, CoveredDays? covered = null) =>
        EraDetector.Analyze(Within(covered), Dimensions, penaltyFactor);

    private IReadOnlyList<EraPeriod> Within(CoveredDays? covered)
    {
        if (covered is not { } days || _periods.Count == 0)
            return _periods;

        var byStart = _periods.ToDictionary(period => period.Start);
        var within = new List<EraPeriod>();
        for (var start = EraWeeks.FirstWholeFrom(days.First); start <= EraWeeks.LastWholeBefore(days.End); start = EraWeeks.Next(start))
            within.Add(byStart.GetValueOrDefault(start) ?? new EraPeriod { Start = start });

        return within;
    }
}

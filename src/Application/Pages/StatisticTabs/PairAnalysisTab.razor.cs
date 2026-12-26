using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class PairAnalysisTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    protected string PairNeverWroteText => ShownPeriod.IsAllTime
        ? "These two members never wrote in the loaded history."
        : $"These two members wrote nothing {ShownPeriod.InPeriod}.";

    [Inject]
    protected PairSliceService PairSliceService { get; set; } = default!;

    protected string? SelectedMemberIdA { get; private set; }
    protected string? SelectedMemberIdB { get; private set; }

    /// <summary>The pair the reader last chose, for the tab a new period creates; whoever wrote nothing in a period gives
    /// way to the busiest there only.</summary>
    private (string? A, string? B) PickedPair
    {
        get => CardView<(string? A, string? B)>(default);
        set => KeepCardView(value);
    }

    /// <summary>Null while computing, or when the two members never wrote together in the loaded history.</summary>
    protected DialogAnalysisResult? PairResult { get; private set; }

    protected const string OverviewPairTabKey = "overview";

    /// <summary>Kept here: the strip is created anew with every pair and period.</summary>
    protected string PairTabKey
    {
        get => CardView(OverviewPairTabKey);
        set => KeepCardView(value);
    }

    protected bool IsComputing { get; private set; }

    protected bool HasMembers => MemberOptions.Count >= 2;

    private StatisticsSettings CurrentSettings => AppState.StatisticsSettings;

    // The pair last asked for, in flight or shown.
    private (DialogAnalysisResult Statistics, string MemberIdA, string MemberIdB)? _requested;

    private readonly SupersedingRun _computation = new();

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        ResolveSelection();
    }

    protected override Task OnParametersSetAsync() => EnsureComputedAsync();

    private void ResolveSelection()
    {
        var options = MemberOptions;
        if (options.Count < 2)
        {
            SelectedMemberIdA = null;
            SelectedMemberIdB = null;
            return;
        }

        var (pickedA, pickedB) = PickedPair;
        SelectedMemberIdA = MemberOption.KeptOrFirst(options, PickedOrShown(pickedA, SelectedMemberIdA), otherThan: pickedB);
        SelectedMemberIdB = MemberOption.KeptOrFirst(options, PickedOrShown(pickedB, SelectedMemberIdB), otherThan: SelectedMemberIdA);

        // Whoever stands in for a member absent from this period stays, or a pick on the other side would change them too.
        string? PickedOrShown(string? pickedId, string? shownId) =>
            options.Any(option => option.Id == pickedId) ? pickedId : shownId;
    }

    private string FirstOtherThan(string userId) => MemberOptions.First(option => option.Id != userId).Id;

    protected Task OnMemberAChanged(string userId) =>
        PickAsync(userId, SelectedMemberIdB == userId ? FirstOtherThan(userId) : SelectedMemberIdB);

    protected Task OnMemberBChanged(string userId) =>
        PickAsync(SelectedMemberIdA == userId ? FirstOtherThan(userId) : SelectedMemberIdA, userId);

    private Task PickAsync(string? memberIdA, string? memberIdB)
    {
        // A picker may answer its own value back: that is no choice of the reader's to keep.
        if ((memberIdA, memberIdB) == (SelectedMemberIdA, SelectedMemberIdB))
            return Task.CompletedTask;

        // The side the reader left alone keeps their own choice, not the one who stands in for it in this period.
        var (pickedA, pickedB) = PickedPair;
        PickedPair = (
            memberIdA == SelectedMemberIdA && pickedA is not null && pickedA != memberIdB ? pickedA : memberIdA,
            memberIdB == SelectedMemberIdB && pickedB is not null && pickedB != memberIdA ? pickedB : memberIdB);
        (SelectedMemberIdA, SelectedMemberIdB) = (memberIdA, memberIdB);
        return EnsureComputedAsync();
    }

    private async Task EnsureComputedAsync()
    {
        if (SelectedMemberIdA is not { } memberIdA || SelectedMemberIdB is not { } memberIdB)
        {
            _computation.Cancel();
            _requested = null;
            PairResult = null;
            IsComputing = false;
            return;
        }

        if (_requested is { } requested && ReferenceEquals(requested.Statistics, Statistics)
            && requested.MemberIdA == memberIdA && requested.MemberIdB == memberIdB)
            return;

        await RecomputeAsync(memberIdA, memberIdB);
    }

    private async Task RecomputeAsync(string memberIdA, string memberIdB)
    {
        // Superseded before the render below, so the pair in flight never lands over the cleared result.
        var run = _computation.Start();
        var statistics = Statistics;

        _requested = (statistics, memberIdA, memberIdB);
        IsComputing = true;
        PairResult = null;
        await StateHasChangedSafeAsync();

        var (completed, slice) = await run.CompleteAsync(token =>
            PairSliceService.GetPairSliceAsync(statistics, memberIdA, memberIdB, CurrentSettings, token));

        // Superseded mid-flight: the newer request owns the UI.
        if (!completed)
            return;

        PairResult = slice;
        IsComputing = false;
        await StateHasChangedSafeAsync();
    }

    public override void Dispose()
    {
        _computation.Cancel();
        base.Dispose();
    }
}

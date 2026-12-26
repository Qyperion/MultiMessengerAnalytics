using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public sealed record MemberColorChip(string Name, string Color, int Messages);

/// <summary>Chips that do not fit fold, quietest first, into "+n"; js/member-legend.js measures the fit.</summary>
public class MemberColorLegendComponent : ComponentBase, IAsyncDisposable
{
    [Inject]
    protected IJSInvoker JsInvoker { get; set; } = default!;

    [Parameter, EditorRequired] public DialogAnalysisResult Statistics { get; set; } = default!;

    /// <summary>Pass the page's map so the chips match every tab; null builds a map of its own.</summary>
    [Parameter] public IReadOnlyDictionary<string, string>? ColorMap { get; set; }

    [Parameter] public RenderFragment? Extra { get; set; }

    protected ElementReference Legend { get; set; }

    protected bool AreChipsShown { get; private set; } = true;

    protected IReadOnlyList<MemberColorChip> MemberChips { get; private set; } = [];
    protected IReadOnlyList<MemberColorChip> ShownChips { get; private set; } = [];
    protected IReadOnlyList<MemberColorChip> FoldedChips { get; private set; } = [];
    protected int OthersCount { get; private set; }
    protected int AllMessages { get; private set; }

    protected static string AllColor => UserColorsPalette.Aggregate;
    protected static string OthersColor => UserColorsPalette.Others;

    protected string FoldedLabel => FoldLabel(FoldedChips.Count);

    /// <summary>The widest "+n" label, for the browser to measure.</summary>
    protected string WidestFoldedLabel => FoldLabel(MemberChips.Count);

    private DialogAnalysisResult? _built;

    // Null until the browser has measured the row: every chip is drawn and the row clips what overflows.
    private int? _fittingChipCount;

    private DotNetObjectReference<MemberColorLegendComponent>? _reference;
    private bool _isAttached;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_built, Statistics))
            return;

        _built = Statistics;
        (MemberChips, OthersCount, AllMessages) = BuildLegend(Statistics, ColorMap);
        (ShownChips, FoldedChips) = FoldChips(MemberChips, _fittingChipCount);

        // Without chips nothing is drawn, so the next analysis with chips brings a new row to attach to.
        if (MemberChips.Count == 0)
            _isAttached = false;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_isAttached || MemberChips.Count == 0)
            return;

        _reference ??= DotNetObjectReference.Create(this);
        _isAttached = await JsInvoker.AttachMemberLegend(Legend, _reference);
    }

    protected void ToggleChips() => AreChipsShown = !AreChipsShown;

    [JSInvokable]
    public Task FitChips(int count) => InvokeAsync(() =>
    {
        if (_fittingChipCount == count)
            return;

        _fittingChipCount = count;
        (ShownChips, FoldedChips) = FoldChips(MemberChips, count);
        StateHasChanged();
    });

    public static (IReadOnlyList<MemberColorChip> Chips, int OthersCount, int AllMessages) BuildLegend(
        DialogAnalysisResult statistics, IReadOnlyDictionary<string, string>? colorMap = null)
    {
        var context = new GroupPresentationContext(statistics, colorMap);
        var userColorMap = context.UserColorMap;

        var chips = new List<MemberColorChip>();
        var othersCount = 0;

        // The color map's own ranking, so the vivid/neutral split lines up with the chip order.
        foreach (var user in context.UsersStatistics.OrderByDescending(u => u.CountStatistics.MessagesCount))
        {
            if (!userColorMap.TryGetValue(GroupPresentationContext.ResolveMemberId(user), out var color))
                continue;

            if (color == UserColorsPalette.Others)
                othersCount++;
            else
                chips.Add(new MemberColorChip(
                    GroupPresentationContext.ResolveMemberName(user), color, user.CountStatistics.MessagesCount));
        }

        return (chips, othersCount, context.AllUsersStatistics.CountStatistics.MessagesCount);
    }

    /// <summary>A null count (the row not measured yet) keeps every chip.</summary>
    public static (IReadOnlyList<MemberColorChip> Shown, IReadOnlyList<MemberColorChip> Folded) FoldChips(
        IReadOnlyList<MemberColorChip> chips, int? fittingCount)
    {
        var shownCount = Math.Clamp(fittingCount ?? chips.Count, 0, chips.Count);
        return ([.. chips.Take(shownCount)], [.. chips.Skip(shownCount)]);
    }

    public static string FoldLabel(int foldedCount) => $"+{NumberFormat.Integer(foldedCount)}";

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_isAttached)
                await JsInvoker.DetachMemberLegend(Legend);
        }
        finally
        {
            _reference?.Dispose();
        }
    }
}

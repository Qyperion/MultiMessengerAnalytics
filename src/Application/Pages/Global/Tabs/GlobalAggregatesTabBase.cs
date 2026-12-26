using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

/// <param name="Magnitude">What "×" divides in a row that is not a <paramref name="Sum"/>: a length per message reads
/// the same against one member or many.</param>
/// <param name="Sum">A count or a total that adds up over chats: in a group it also reads for the average other member,
/// as the Overview does.</param>
/// <param name="SumFormat">Writes the average other member's <paramref name="Sum"/>, which needs not be whole.</param>
public sealed record ScopeStatRow(
    string Name,
    Func<GlobalScope, string> Value,
    string? Tooltip = null,
    Func<GlobalScope, double?>? Magnitude = null,
    Func<ChatSummaryTotals, double?>? Sum = null,
    Func<double, string>? SumFormat = null)
{
    public static ScopeStatRow Count(string name, Func<ChatSummaryTotals, long> count, string? tooltip = null) =>
        new(name, scope => NumberFormat.Integer(count(scope)), tooltip, Sum: totals => count(totals), SumFormat: NumberFormat.Average);

    /// <summary>A scope without a magnitude, such as a call time no call kept, is not comparable.</summary>
    public string Ratio(GlobalScope first, GlobalScope second) =>
        (Magnitude ?? Sum) is { } magnitude && magnitude(first) is { } numerator && magnitude(second) is { } denominator
            ? ParticipantRatio.Of(numerator, denominator)
            : ParticipantRatio.NotComparable;

    /// <summary>A row without a <see cref="Sum"/> has no average other member.</summary>
    public string AverageMemberValue(IReadOnlyList<ChatComparisonRow> chats) =>
        Sum is { } sum && SumFormat is { } format ? format(AverageMember.Sums(chats, sum).OtherMember) : Placeholder.Missing;

    /// <summary>A row without a <see cref="Sum"/> is not comparable this way.</summary>
    public string RatioToAverageMember(IReadOnlyList<ChatComparisonRow> chats)
    {
        if (Sum is not { } sum)
            return ParticipantRatio.NotComparable;

        var (mine, otherMember) = AverageMember.Sums(chats, sum);
        return ParticipantRatio.Of(mine, otherMember);
    }
}

public abstract class GlobalAggregatesTabBase : GlobalTabBase
{
    protected GlobalAggregatesView View => GetOrCompute(nameof(View), () => new GlobalAggregatesView(Result, Scope));

    protected IReadOnlyList<GlobalScopeView> Scopes => View.Scopes;

    private GlobalScopeView MeScope => View.ScopeByKey(GlobalAggregatesView.MeKey);
    private GlobalScopeView PartnersScope => View.ScopeByKey(GlobalAggregatesView.PartnersKey);
    private GlobalScopeView AllScope => View.ScopeByKey(GlobalAggregatesView.AllKey);

    private const string AverageMemberTitle = "Average other member";

    private string AverageMemberRatioHint =>
        $"{MeScope.Name} ÷ the average other member, as on the Overview: in each group where both sides wrote, from the " +
        $"ranking floor, the other members' count divided among them, added up over those groups against my count in them. " +
        $"Above 1× {MeScope.Name} is higher, below 1× the average other member is.";

    protected ComparisonTableModel ScopeTable(IReadOnlyList<ScopeStatRow> rows) => IsGroup ? GroupScopeTable(rows) : new(
        [
            new(MeScope.Name),
            new(PartnersScope.Name),
            ComparisonColumn.Ratio(ParticipantRatio.Hint(MeScope.Name, PartnersScope.Name)),
            new(AllScope.Name),
        ],
        [.. rows.Select(row => new ComparisonRow(
            row.Name,
            [
                row.Value(MeScope.Scope),
                row.Value(PartnersScope.Scope),
                row.Ratio(MeScope.Scope, PartnersScope.Scope),
                row.Value(AllScope.Scope),
            ],
            row.Tooltip))]);

    private ComparisonTableModel GroupScopeTable(IReadOnlyList<ScopeStatRow> rows) => new(
        [
            new(MeScope.Name),
            new(AverageMemberTitle),
            ComparisonColumn.Ratio(AverageMemberRatioHint),
            new(PartnersScope.Name),
            ComparisonColumn.Ratio(ParticipantRatio.Hint(MeScope.Name, PartnersScope.Name)),
            new(AllScope.Name),
        ],
        [.. rows.Select(row => new ComparisonRow(
            row.Name,
            [
                row.Value(MeScope.Scope),
                row.AverageMemberValue(View.ComparedChats),
                row.RatioToAverageMember(View.ComparedChats),
                row.Value(PartnersScope.Scope),
                row.Ratio(MeScope.Scope, PartnersScope.Scope),
                row.Value(AllScope.Scope),
            ],
            row.Tooltip))]);

    protected virtual string ScopeIntro => IsGroup
        ? "Me = my messages across all groups · Average other member = in each group the other members' count divided " +
          "among them, added up over the groups where both sides wrote · Other members = every other member merged · " +
          "All = whole-group totals."
        : "Me = my messages · Partners = everyone who writes to me · All = the whole conversation.";
}

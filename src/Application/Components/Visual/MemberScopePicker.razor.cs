using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MemberScopePickerComponent : ComponentBase
{
    /// <summary>AntDesign Select shows its placeholder for a null value, so the whole-dialog scope travels under this
    /// key; member ids are numeric, so it never collides with one.</summary>
    public const string AllMembersKey = "all";

    [Parameter, EditorRequired] public DialogAnalysisResult Statistics { get; set; } = default!;

    /// <summary>Null selects the whole dialog.</summary>
    [Parameter] public string? Value { get; set; }

    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    protected bool IsGroup => Statistics.DialogKind == DialogKind.Group;

    /// <summary>With one participant "All" and that person are the same scope.</summary>
    protected bool HasChoice => IsGroup || !ComparisonColumns.HasOneParticipant(Statistics.UsersStatistics);

    protected IReadOnlyList<MemberOption> GroupOptions { get; private set; } = [];

    /// <summary>AntDesign Select answers a stale Value by raising ValueChanged with it, undoing the choice, so the
    /// parent's Value is adopted only when the parent itself changes it, or with a new dialog.</summary>
    protected string? SelectedMemberId { get; private set; }

    protected string SelectedKey => SelectedMemberId ?? AllMembersKey;

    private DialogAnalysisResult? _built;
    private string? _adoptedValue;

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_built, Statistics))
        {
            _built = Statistics;
            GroupOptions = BuildGroupOptions(Statistics);
            AdoptValue();
        }
        else if (Value != _adoptedValue)
        {
            AdoptValue();
        }
    }

    private void AdoptValue()
    {
        _adoptedValue = Value;
        SelectedMemberId = Value;
    }

    public static IReadOnlyList<MemberOption> BuildGroupOptions(DialogAnalysisResult statistics) =>
    [
        new(AllMembersKey, MemberDisplayName.OfScope(statistics.WholeDialogStatistics)),
        .. new GroupPresentationContext(statistics).RankedMembers(nameof(BuildGroupOptions), MemberOption.WithMessages),
    ];

    public static string? ToMemberId(string key) => key == AllMembersKey ? null : key;

    protected Task OnGroupKeyChanged(string key) => SelectMember(ToMemberId(key));

    protected Task OnPrivateValueChanged(string? memberId) => SelectMember(memberId);

    private Task SelectMember(string? memberId)
    {
        SelectedMemberId = memberId;
        return ValueChanged.InvokeAsync(memberId);
    }
}

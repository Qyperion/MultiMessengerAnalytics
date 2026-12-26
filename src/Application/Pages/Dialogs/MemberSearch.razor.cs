using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

public class MemberSearchComponent : ComponentBase
{
    [Parameter, EditorRequired]
    public IReadOnlyList<MemberOption> Options { get; set; } = [];

    [Parameter]
    public string? MemberId { get; set; }

    [Parameter]
    public EventCallback<string?> MemberIdChanged { get; set; }

    /// <summary>The found member's facts, for the shown period.</summary>
    [Parameter]
    public MemberSearchSummary? Summary { get; set; }

    protected const string Hint = "Highlights this member's row in the tables and adds them to the member charts.";

    // AntDesign leaves stale search text in the box after Escape or a clear, so a clear re-creates the picker.
    protected int SearchKey { get; private set; }

    protected void ResetSearch() => SearchKey++;

    /// <summary>AntDesign Select answers a stale Value by raising ValueChanged with it, undoing the pick, so the
    /// parent's member is adopted only when the parent itself changes it.</summary>
    protected string? SelectedMemberId { get; private set; }

    private string? _adoptedMemberId;

    protected override void OnParametersSet()
    {
        if (MemberId == _adoptedMemberId)
            return;

        _adoptedMemberId = MemberId;
        SelectedMemberId = MemberId;
    }

    protected Task OnPicked(string? memberId)
    {
        SelectedMemberId = memberId;
        return MemberIdChanged.InvokeAsync(memberId);
    }
}

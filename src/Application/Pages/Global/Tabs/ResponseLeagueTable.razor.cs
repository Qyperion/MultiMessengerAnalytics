using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class ResponseLeagueTableComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string ResponseTitle { get; set; } = string.Empty;

    [Parameter, EditorRequired] public IReadOnlyList<ResponseLeagueEntry> Rows { get; set; } = [];

    [Parameter, EditorRequired] public int PageSize { get; set; }

    /// <summary>Whether the message times carry their seconds.</summary>
    [Parameter, EditorRequired] public bool ToTheSecond { get; set; }

    protected string FormatGap(TimeSpan? gap) => gap.FormatTurnGap(ToTheSecond);
}

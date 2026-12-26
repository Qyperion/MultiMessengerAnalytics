using Microsoft.AspNetCore.Components;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class KpiGridComponent : ComponentBase
{
    private int _tileCount;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter] public KpiTileWidth TileWidth { get; set; } = KpiTileWidth.Standard;

    protected string RootClass => TileWidth == KpiTileWidth.Wide ? "kpi-grid kpi-grid--wide" : "kpi-grid kpi-grid--standard";

    protected string TilesStyle => string.Create(CultureInfo.InvariantCulture, $"--kpi-tiles:{_tileCount}");

    internal void AddTile()
    {
        _tileCount++;
        StateHasChanged();
    }

    internal void RemoveTile()
    {
        _tileCount--;
        StateHasChanged();
    }
}

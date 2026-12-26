using Microsoft.AspNetCore.Components;

using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>Not AntDesign's <c>Statistic</c>: it re-parses a formatted number in the current culture, so a regional
/// "22 615" or "3,5" came out as "22,615" or "4".</summary>
public class KpiCardComponent : ComponentBase, IDisposable
{
    [CascadingParameter] public KpiGridComponent? Grid { get; set; }

    [Parameter] public string? Title { get; set; }

    [Parameter] public string? Hint { get; set; }

    [Parameter] public string? HintSettingsHref { get; set; }

    [Parameter] public string? Value { get; set; }

    [Parameter] public string? Unit { get; set; }

    [Parameter] public string? Caption { get; set; }

    /// <summary>Takes precedence over <see cref="Caption"/>.</summary>
    [Parameter] public RenderFragment? CaptionTemplate { get; set; }

    /// <summary>Without quotation marks: the component adds them.</summary>
    [Parameter] public string? Quote { get; set; }

    [Parameter] public RenderFragment? Action { get; set; }

    [Parameter] public Icon? Icon { get; set; }

    /// <summary>Takes precedence over <see cref="Icon"/>.</summary>
    [Parameter] public RenderFragment? PrefixTemplate { get; set; }

    [Parameter] public bool ValueIsGlyph { get; set; }

    [Parameter] public KpiCardVariant Variant { get; set; } = KpiCardVariant.Card;

    protected string RootClass => Variant == KpiCardVariant.Card ? "kpi-card ant-card ant-card-bordered" : "kpi-card";

    protected string? BodyClass => Variant == KpiCardVariant.Card ? "ant-card-body" : null;

    protected string ContentClass =>
        "ant-statistic-content" + (ValueIsGlyph ? " kpi-card__glyph" : "") + (PrefixTemplate is null && Icon is not null ? " kpi-card__with-icon" : "");

    protected override void OnInitialized() => Grid?.AddTile();

    public void Dispose() => Grid?.RemoveTile();
}

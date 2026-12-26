using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ReciprocityPairsTableComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<ReciprocityPairRow> Pairs { get; set; } = [];

    [Parameter, EditorRequired] public string ReciprocityHint { get; set; } = string.Empty;
}

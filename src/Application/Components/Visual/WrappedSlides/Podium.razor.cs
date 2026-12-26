using Microsoft.AspNetCore.Components;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class PodiumComponent : ComponentBase
{
    // In percent of the podium's height, by rank.
    private static readonly int[] StepHeights = [100, 72, 56];

    // Ranks: the winner stands in the middle.
    protected static readonly int[] FromLeftToRight = [1, 0, 2];

    /// <summary>Three places, the first first.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<WrappedPodiumPlace> Places { get; set; } = default!;

    protected string StepStyle(int rank) => string.Create(CultureInfo.InvariantCulture,
        $"height: {StepHeights[rank]}%; background: {Places[rank].Color}; color: {WrappedColors.TextOn(Places[rank].Color)}; --wr-index: {rank};");
}

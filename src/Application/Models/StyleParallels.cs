using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

public enum StyleProfileView
{
    Parallel,
    Radar,
}

public sealed record StyleParallelAxis(StyleDimension Dimension, string Label);

/// <param name="Values">One per axis, in the axes' order and units; null where the member has no value, and the line
/// then skips that axis.</param>
/// <param name="ValueLines">One per axis: its label with the value as the raw-values table writes it.</param>
public sealed record StyleParallelLine(
    string Name, string Color, IReadOnlyList<double?> Values, IReadOnlyList<string> ValueLines);

/// <summary>Every style dimension as an axis of its own, and a line per member across them.</summary>
public sealed record StyleParallels(IReadOnlyList<StyleParallelAxis> Axes, IReadOnlyList<StyleParallelLine> Lines)
{
    public bool HasLines => Axes.Count > 0 && Lines.Count > 0;
}

namespace MultiMessengerAnalytics.Application.Models;

public sealed record MirroredBarPoint(string Category, decimal Value);

public sealed record MirroredBarSide(string Name, IReadOnlyList<MirroredBarPoint> Points);

/// <summary>Two people over the same categories in the same order; the left one is drawn away from zero to the left.</summary>
public sealed record MirroredBars(MirroredBarSide Left, MirroredBarSide Right)
{
    public int Rows => Math.Max(Left.Points.Count, Right.Points.Count);

    public decimal Peak => Left.Points.Concat(Right.Points).Select(point => point.Value).DefaultIfEmpty().Max();
}

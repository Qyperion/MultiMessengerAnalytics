using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Color">The member's own color, at full strength.</param>
public sealed record MemberLifelineSource(
    string Name, DateTime FirstDay, DateTime LastDay, int ActiveDays, int Messages, string Color);

/// <param name="Fill">The member's color, the paler the smaller the share of the days from the first to the last one they
/// wrote on.</param>
/// <param name="DrawnTo">Where the bar ends on the axis: the end of the last day, or later for a span too short to see.</param>
public sealed record MemberLifeline(
    string Name, DateTime FirstDay, DateTime LastDay, int ActiveDays, int Messages, string Fill, DateTime DrawnTo);

/// <summary>A bar per member from their first message day to their last, the earliest comer on top.</summary>
public sealed record MemberLifelines(IReadOnlyList<MemberLifeline> Lines)
{
    /// <summary>A member who showed up on a handful of scattered days still reads as a bar of their color.</summary>
    public const double PalestStrength = 0.3;

    /// <summary>Of the whole axis: about six pixels of the plot at 1920×1080, the least a bar stays visible at.</summary>
    public const double NarrowestSpanShare = 0.004;

    public static MemberLifelines Empty { get; } = new([]);

    /// <summary>Members who start on the same day keep the order they came in.</summary>
    public static MemberLifelines Of(IEnumerable<MemberLifelineSource> members)
    {
        var ordered = members.OrderBy(member => member.FirstDay).ToList();
        if (ordered.Count == 0)
            return Empty;

        var narrowestSpan = NarrowestSpan(ordered[0].FirstDay, ordered.Max(member => member.LastDay));
        return new MemberLifelines(
        [
            .. ordered.Select(member => new MemberLifeline(
                member.Name, member.FirstDay, member.LastDay, member.ActiveDays, member.Messages,
                FillOf(member.Color, DensityOf(member)),
                DrawnEnd(member.FirstDay, member.LastDay, narrowestSpan))),
        ]);
    }

    /// <summary>The least a bar spans on an axis that runs from <paramref name="firstDay"/> to the end of
    /// <paramref name="lastDay"/>.</summary>
    internal static TimeSpan NarrowestSpan(DateTime firstDay, DateTime lastDay) =>
        TimeSpan.FromTicks((long)((EndOf(lastDay) - firstDay).Ticks * NarrowestSpanShare));

    /// <summary>The end of the last day, or later for a span too short to see.</summary>
    internal static DateTime DrawnEnd(DateTime firstDay, DateTime lastDay, TimeSpan narrowestSpan)
    {
        var narrowestEnd = firstDay + narrowestSpan;
        return EndOf(lastDay) > narrowestEnd ? EndOf(lastDay) : narrowestEnd;
    }

    private static DateTime EndOf(DateTime day) => day.Date.AddDays(1);

    /// <summary>0..1: the share of the days from the first to the last one the member wrote on.</summary>
    private static double DensityOf(MemberLifelineSource member)
    {
        int spanDays = (member.LastDay.Date - member.FirstDay.Date).Days + 1;
        return Math.Clamp((double)member.ActiveDays / spanDays, 0, 1);
    }

    private static string FillOf(string color, double density)
    {
        double strength = PalestStrength + (1 - PalestStrength) * density;
        return HexColor.Parse(color).TowardWhite(1 - strength, MidpointRounding.AwayFromZero).ToString();
    }
}

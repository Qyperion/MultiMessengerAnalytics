namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>How a chat's pace moves over the years: lively spells of a few weeks, quiet ones, now and then a break with
/// no talk at all, and usual stretches between them, so its months differ as a real chat's do. On average it keeps the
/// rate the chat's plan gives.</summary>
internal sealed class Pace
{
    private readonly List<(DateOnly Until, double Factor)> _spells = [];

    public Pace(Random random)
    {
        var day = DateOnly.FromDateTime(WorldGenerator.StartUtc);
        var lastDay = DateOnly.FromDateTime(WorldGenerator.EndUtc);
        while (day <= lastDay)
        {
            var roll = random.NextDouble();
            var (factor, days) = roll switch
            {
                < 0.25 => (1.8 + (random.NextDouble() * 1.2), random.Next(7, 36)),
                < 0.55 => (0.15 + (random.NextDouble() * 0.35), random.Next(10, 61)),
                < 0.62 => (0.0, random.Next(5, 19)),
                _ => (0.8 + (random.NextDouble() * 0.4), random.Next(14, 61)),
            };
            day = day.AddDays(days);
            _spells.Add((day, factor));
        }
    }

    /// <summary>How many times the plan's rate the chat talks on the day.</summary>
    public double On(DateOnly day)
    {
        foreach (var (until, factor) in _spells)
        {
            if (day < until)
                return factor;
        }

        return 1;
    }
}

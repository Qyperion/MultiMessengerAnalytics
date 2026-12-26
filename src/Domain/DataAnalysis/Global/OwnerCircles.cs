using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Circles;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <param name="Layer">0-based index into <see cref="StatisticsConstants.Circles.LayerBounds"/>;
/// <see cref="OwnerCircles.OutsideLayer"/> past the last bound.</param>
public sealed record CirclePerson(string DialogId, int Messages, int Layer);

/// <param name="PeopleInBand">One count per <see cref="StatisticsConstants.Circles.TrustThresholds"/> entry: the people from
/// that threshold up to the next one.</param>
public sealed record CircleYear(int Year, IReadOnlyList<int> PeopleInBand);

public enum CircleMoveKind
{
    JoinedTopFifteen,
    LeftTopFifteen,
    MovedUp,
    MovedDown,
}

public sealed record CircleMove(
    string DialogId, CircleMoveKind Kind, int LayerBefore, int LayerNow, int MessagesBefore, int MessagesNow);

/// <summary>
/// The owner's private chats ranked by the messages of the last 365 statistics days, up to the scope's last active day, and
/// cut into layers of 5, 15, 50 and 150 people, as in Dunbar's circles. The years are calendar years, like the summaries'
/// monthly activity. Computed on display, never stored.
/// </summary>
public sealed class OwnerCircles
{
    public static int OutsideLayer => LayerBounds.Count;

    private const int TopFifteenLayers = 2;

    public DateTime WindowStart { get; }

    /// <summary>The scope's last active day.</summary>
    public DateTime WindowEnd { get; }

    /// <summary>Everyone written with in the window, the busiest first.</summary>
    public IReadOnlyList<CirclePerson> People { get; }

    public IReadOnlyList<int> PeopleAtLeast { get; }

    public IReadOnlyList<CircleYear> ByYear { get; }

    /// <summary>Against the 365 days before the window; only those who joined or left the top 15 or moved between its two
    /// layers, since moves further out are mostly a few messages either way.</summary>
    public IReadOnlyList<CircleMove> Moves { get; }

    /// <param name="lastActiveDay">The scope's last active day, which closes the window.</param>
    public OwnerCircles(IEnumerable<ChatSummary> privateChats, DateTime lastActiveDay)
    {
        ArgumentNullException.ThrowIfNull(privateChats);

        var chats = privateChats.ToList();
        WindowEnd = lastActiveDay.Date;
        WindowStart = WindowEnd.AddDays(1 - WindowDays);

        People = Ranked(chats, WindowStart, WindowEnd);
        var before = Ranked(chats, WindowStart.AddDays(-WindowDays), WindowStart.AddDays(-1));
        PeopleAtLeast = CountsAtLeast(People.Select(person => person.Messages));
        ByYear = BuildByYear(chats, WindowEnd.Year);
        Moves = BuildMoves(People, before);
    }

    private static List<CirclePerson> Ranked(IReadOnlyList<ChatSummary> chats, DateTime first, DateTime last) =>
    [
        .. chats
            .Select(chat => (chat.DialogId, Messages: chat.All.MessagesBetween(first, last)))
            .Where(entry => entry.Messages > 0)
            .OrderByDescending(entry => entry.Messages)
            .ThenBy(entry => entry.DialogId, StringComparer.Ordinal)
            .Select((entry, index) => new CirclePerson(entry.DialogId, entry.Messages, LayerOf(index))),
    ];

    private static int LayerOf(int rank)
    {
        for (int layer = 0; layer < LayerBounds.Count; layer++)
        {
            if (rank < LayerBounds[layer])
                return layer;
        }
        return OutsideLayer;
    }

    private static List<int> CountsAtLeast(IEnumerable<int> messages)
    {
        var all = messages.ToList();
        return [.. TrustThresholds.Select(threshold => all.Count(count => count >= threshold))];
    }

    private static List<int> CountsInBands(IEnumerable<int> messages)
    {
        var atLeast = CountsAtLeast(messages);
        return [.. atLeast.Select((count, band) => band + 1 < atLeast.Count ? count - atLeast[band + 1] : count)];
    }

    private static List<CircleYear> BuildByYear(IReadOnlyList<ChatSummary> chats, int lastYear)
    {
        var years = chats
            .SelectMany(chat => chat.All.MonthlyActivity)
            .Where(month => month.MessagesCount > 0)
            .Select(month => month.Year)
            .ToList();
        if (years.Count == 0)
            return [];

        // A message on 1 January before the day starts belongs to the last day of the year before, yet its month is
        // January: the clock's year may outrun the last active day's.
        var endYear = Math.Max(lastYear, years.Max());
        return
        [
            .. Enumerable.Range(years.Min(), endYear - years.Min() + 1).Select(year => new CircleYear(
                year, CountsInBands(chats.Select(chat => chat.All.MessagesIn(year))))),
        ];
    }

    private static List<CircleMove> BuildMoves(IReadOnlyList<CirclePerson> now, IReadOnlyList<CirclePerson> before)
    {
        var nowById = now.ToDictionary(person => person.DialogId, StringComparer.Ordinal);
        var beforeById = before.ToDictionary(person => person.DialogId, StringComparer.Ordinal);

        var moves = new List<CircleMove>();
        foreach (var id in nowById.Keys.Union(beforeById.Keys, StringComparer.Ordinal))
        {
            var current = nowById.GetValueOrDefault(id);
            var earlier = beforeById.GetValueOrDefault(id);
            int layerNow = current?.Layer ?? OutsideLayer;
            int layerBefore = earlier?.Layer ?? OutsideLayer;
            if (layerNow == layerBefore || Math.Min(layerNow, layerBefore) >= TopFifteenLayers)
                continue;

            var kind = (layerNow < TopFifteenLayers, layerBefore < TopFifteenLayers) switch
            {
                (true, false) => CircleMoveKind.JoinedTopFifteen,
                (false, true) => CircleMoveKind.LeftTopFifteen,
                _ when layerNow < layerBefore => CircleMoveKind.MovedUp,
                _ => CircleMoveKind.MovedDown,
            };
            moves.Add(new CircleMove(id, kind, layerBefore, layerNow, earlier?.Messages ?? 0, current?.Messages ?? 0));
        }

        return
        [
            .. moves
                .OrderBy(move => move.Kind)
                .ThenByDescending(move => Math.Max(move.MessagesNow, move.MessagesBefore))
                .ThenBy(move => move.DialogId, StringComparer.Ordinal),
        ];
    }
}

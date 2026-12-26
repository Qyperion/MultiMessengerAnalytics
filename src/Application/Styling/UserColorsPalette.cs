namespace MultiMessengerAnalytics.Application.Styling;

public static class UserColorsPalette
{
    /// <summary>The dialog owner.</summary>
    public const string Primary = AntPresetColors.Blue6;

    public const string Secondary = AntPresetColors.Green6;

    public const string Aggregate = AntPresetColors.Gray7;

    /// <summary>The "All" series drawn as columns behind the members' lines: pale enough for every line to read over
    /// it.</summary>
    public const string AggregateColumns = AntPresetColors.Gray5;

    /// <summary>Lighter than <see cref="Aggregate"/>, the "All" series, so the two never read alike.</summary>
    public const string Others = AntPresetColors.Gray6;

    /// <summary>
    /// Gold comes late: it is most easily confused with orange, and a global page's chats start at orange, so five
    /// compared chats would otherwise end on gold.
    /// </summary>
    public static IReadOnlyList<string> Series { get; } =
    [
        Primary,
        Secondary,
        AntPresetColors.Orange6,
        AntPresetColors.Purple6,
        AntPresetColors.Magenta6,
        AntPresetColors.Cyan6,
        AntPresetColors.GeekBlue6,
        AntPresetColors.Red6,
        AntPresetColors.Gold6,
        AntPresetColors.Lime6,
        AntPresetColors.Volcano6,
        AntPresetColors.Purple7,
        AntPresetColors.Magenta7,
        AntPresetColors.Cyan7,
    ];

    /// <summary>At most <see cref="Series"/>' length (pinned by test), and below it on purpose: ~12 vivid series on one
    /// chart is the edge of legibility. Breakdown rows past it stay distinct; only their chart color folds.</summary>
    public const int TopColorCount = 12;

    public static string ColorAt(int index) =>
        index >= 0 && index < Series.Count ? Series[index] : Others;

    public static string MemberColor(IReadOnlyDictionary<string, string> colorMap, string? userId) =>
        userId is not null && colorMap.TryGetValue(userId, out var color) ? color : Others;

    /// <summary>False for a member the map folds onto <see cref="Others"/>.</summary>
    public static bool HasOwnColor(IReadOnlyDictionary<string, string> colorMap, string userId) =>
        colorMap.TryGetValue(userId, out var color) && color != Others;

    public static string MemberColorOrAggregate(IReadOnlyDictionary<string, string> colorMap, string userId) =>
        colorMap.TryGetValue(userId, out var color) ? color : Aggregate;

    /// <summary>
    /// For members a chart draws on their own while the legend folds them onto "Others", so no <see cref="Series"/>
    /// hue, <see cref="Aggregate"/> or <see cref="Others"/> repeats them. All carry a white bar label.
    /// </summary>
    public static IReadOnlyList<string> OutsideLegend { get; } =
    [
        "#8d6e63",
        "#607d8b",
        "#827717",
        "#8e6c8a",
        "#4f7a74",
        "#a1887f",
    ];

    /// <summary>
    /// A member the map folds onto <see cref="Others"/> takes the next <see cref="OutsideLegend"/> shade in this
    /// chart's order, so one shade may mean different members on two charts. A null id is the folded "Others" itself.
    /// </summary>
    public static IReadOnlyList<string> ShownMemberColors(IReadOnlyDictionary<string, string> colorMap, IReadOnlyList<string?> userIds)
    {
        var colors = userIds.Select(id => MemberColor(colorMap, id)).ToArray();
        int outsideLegendCount = 0;
        for (int i = 0; i < colors.Length; i++)
        {
            if (userIds[i] is not null && colors[i] == Others)
                colors[i] = OutsideLegend[outsideLegendCount++ % OutsideLegend.Count];
        }

        return colors;
    }

    public static IReadOnlyList<string> ChartColorsUsersOnly { get; } = [Primary, Secondary];
}

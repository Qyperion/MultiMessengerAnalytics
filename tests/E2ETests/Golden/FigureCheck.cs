using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Golden;

/// <summary>The figures of one test against the counted ones. Every mismatch is kept with where it was read, so one run
/// tells them all, and the test fails at the end with the list.</summary>
internal sealed class FigureCheck
{
    private static readonly CultureInfo UnitedStates = CultureInfo.GetCultureInfo("en-US");

    private readonly List<string> _mismatches = [];

    /// <summary>A count as the regional format the sessions are signed in with writes it.</summary>
    public static string Count(int value) => value.ToString("N0", UnitedStates);

    /// <summary>A day as the regional format the sessions are signed in with writes it.</summary>
    public static string Day(DateOnly day) => day.ToString("d", UnitedStates);

    public void Equal(string where, string expected, string? shown)
    {
        if (!string.Equals(expected, shown, StringComparison.Ordinal))
            _mismatches.Add($"{where}: counted “{expected}”, shown “{shown}”");
    }

    public void Equal(string where, int expected, string? shown) => Equal(where, Count(expected), shown);

    public void Equal(string where, IReadOnlyList<string> expected, IReadOnlyList<string> shown)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(shown);

        if (!expected.SequenceEqual(shown, StringComparer.Ordinal))
            _mismatches.Add($"{where}: counted [{string.Join(", ", expected)}], shown [{string.Join(", ", shown)}]");
    }

    /// <summary>A sentence holding the counted figure among the app's own words.</summary>
    public void Holds(string where, string expected, string? shown)
    {
        if (shown is null || !shown.Contains(expected, StringComparison.Ordinal))
            _mismatches.Add($"{where}: counted “{expected}” in “{shown}”");
    }

    /// <summary>A figure the source does not tell is left out, not shown as nothing.</summary>
    public void Absent(string where, bool isShown)
    {
        if (isShown)
            _mismatches.Add($"{where}: shown, though the source does not tell it");
    }

    public async Task KpiAsync(IPage page, string where, string title, string figure, string? caption = null, string? quote = null)
    {
        var kpi = await Figures.KpiAsync(page, title);
        Equal($"{where} › {title}", figure, kpi.Figure);
        if (caption is not null)
            Holds($"{where} › {title} (caption)", caption, kpi.Caption);
        if (quote is not null)
            Equal($"{where} › {title} (quote)", quote, kpi.Quote);
    }

    public async Task CellAsync(IPage page, string where, string row, string column, string expected, string? card = null) =>
        Equal($"{where} › {row} × {column}", expected, await Figures.CellAsync(page, row, column, card));

    public void AssertClean() =>
        Assert.True(_mismatches.Count == 0, $"{_mismatches.Count} figure(s) differ from the counted ones:{Environment.NewLine}{string.Join(Environment.NewLine, _mismatches)}");
}

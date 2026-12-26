using AwesomeAssertions;

using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Guards.SourceScan;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>A chart of a conversation takes a member's color from the page's map, never by the member's place in the
/// chart: in a period where one of two wrote, or in a group, that place is someone else's.</summary>
public partial class PalettePositionGuardTests
{
    private static readonly string[] ScannedFolders = ["src/Application/Pages/StatisticTabs/", "src/Application/Components/"];

    [Fact]
    public void MemberColors_ComeFromThePagesMap_NotByPosition() =>
        ColorsByPosition(Repository).Should().BeEmpty();

    [Theory]
    [InlineData("        CreateChartOptions<ChartPoint>(UserColorsPalette.ChartColorsUsersOnly);")]
    [InlineData("            .Select((user, index) => new Entry(user, UserColorsPalette.ColorAt(index)))")]
    public void AColorTakenByPosition_IsFlagged(string line) =>
        ColorsByPosition([Sample("Pages/StatisticTabs/ProbeTab.razor.cs", line)]).Should().ContainSingle();

    private static IEnumerable<Violation> ColorsByPosition(IReadOnlyList<SourceFile> files) =>
        from file in files
        where ScannedFolders.Any(folder => file.RelativePath.StartsWith(folder, StringComparison.Ordinal))
        from index in Enumerable.Range(0, file.Code.Length)
        where ColorByPosition().IsMatch(file.Code[index])
        select new Violation(file.RelativePath, index + 1, Fragment(file.Code[index]));

    [GeneratedRegex(@"\bUserColorsPalette\.(?:ChartColorsUsersOnly|ColorAt)\b")]
    private static partial Regex ColorByPosition();
}

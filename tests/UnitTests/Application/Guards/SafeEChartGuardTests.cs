using AwesomeAssertions;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

public partial class SafeEChartGuardTests
{
    private const string Wrapper = "src/Application/Components/Charts/SafeEChart.razor";

    [Fact]
    public void EveryEChart_GoesThroughSafeEChart()
    {
        // Act
        var bare = BareECharts(SourceScan.Repository);

        // Assert
        bare.Should().BeEmpty("a bare EChart that fails leaves an empty area with nothing in the log");
    }

    [Fact]
    public void Scan_FindsABareEChart_AndLetsTheWrapperThrough()
    {
        // Arrange
        SourceFile[] sources =
        [
            SourceScan.Sample("Components/Visual/Bare.razor", "<div>", "    <EChart Options=\"@Options\" />", "</div>"),
            SourceScan.Sample("Components/Visual/Wrapped.razor", "<SafeEChart Owner=\"@this\" Options=\"@Options\" />"),
            SourceScan.Sample("Components/Visual/Commented.razor", "@* <EChart Options=\"@Options\" /> *@"),
            new SourceFile(Wrapper, ["<EChart @ref=\"Chart\" />"]),
        ];

        // Act
        var bare = BareECharts(sources);

        // Assert
        bare.Should().ContainSingle().Which.File.Should().Be("src/Application/Components/Visual/Bare.razor");
    }

    private static List<Violation> BareECharts(IEnumerable<SourceFile> sources) =>
    [
        .. sources
            .Where(source => source.IsApplication && source.IsRazor && source.RelativePath != Wrapper)
            .SelectMany(source => source.Code
                .Select((line, index) => (Line: line, Index: index))
                .Where(line => BareEChart().IsMatch(line.Line))
                .Select(line => new Violation(source.RelativePath, line.Index + 1, SourceScan.Fragment(source.Lines[line.Index])))),
    ];

    [GeneratedRegex(@"<EChart(?=[\s/>]|$)")]
    private static partial Regex BareEChart();
}

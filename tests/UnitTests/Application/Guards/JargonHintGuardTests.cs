using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;

using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Guards.SourceScan;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

public partial class JargonHintGuardTests
{
    // Inflections are spelled out: a bare prefix would also catch "Moderators" for "Mode".
    private static readonly string[] JargonWords =
    [
        "bursts?", "turns?", "chains?", "betweenness", "communit(?:y|ies)", "evenness", "concentration", "coverage",
        "reach(?:ed|es)?", "reciprocity", "initiative", "revivers?", "killers?", "monologues?", "rapid-fire", "synchrony",
        "sync", "similarity", "closeness", "richness", "effort", "gini", "recency", "engagement rate", @"eng\. rate",
        "co-attendance", "prime time", "mode",
    ];

    private static readonly Regex Jargon =
        new($@"\b(?:{string.Join('|', JargonWords)})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Allowlist<AllowedLabel, Violation> Allowlist = new(
    [
        .. AllowedLabel.In("src/Application/Pages/StatisticTabs/BalanceTab.razor",
            "The Participation concentration card it sits in carries the hint on its title.",
            "Concentration (Gini)"),
        .. AllowedLabel.In("src/Application/Pages/StatisticTabs/KillerReviverTab.razor",
            "The note above the table defines both and carries the hint.",
            "Killer", "Reviver"),
        .. AllowedLabel.In("src/Application/Pages/StatisticTabs/MonologueTab.razor",
            "The note at the top of the tab defines a monologue.",
            "Total monologues", "Monologues", "In monologues %"),
        .. AllowedLabel.In("src/Application/Pages/StatisticTabs/MonologueTab.razor.cs",
            "The group breakdown sits under the note at the top of the tab, which defines a monologue.",
            "Monologues", "In monologues %"),
        .. AllowedLabel.In("src/Application/Pages/StatisticTabs/WritingAnalysisTab.razor",
            "The card's note right above the table carries the rapid-fire hint, which defines a burst.",
            "Rapid-fire messages %", "Bursts", "Average burst size", "Longest burst"),
    ]);

    [Fact]
    public void JargonLabels_CarryAnExplanation() =>
        Allowlist.Unexcused(Unexplained(Repository)).Should().BeEmpty();

    [Fact]
    public void EveryAllowlistEntry_StillExcusesALabel() =>
        Allowlist.Stale(Unexplained(Repository))
            .Should().BeEmpty("an entry whose label is gone or now explained is stale");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalChatColumns_ExplainTheirJargon(bool isGroup)
    {
        var context = MetricHelpContext.Of(StatisticsSettings.Default);

        ChatTableColumns.OfferedIn(isGroup)
            .Where(column => Jargon.IsMatch(column.Title) && ChatTableColumns.HintOf(column.Key, isGroup, context) is null)
            .Select(column => column.Title)
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("Pages/Probe.razor", "<KpiCard Title=\"Longest burst\" Value=\"@Value\" />")]
    [InlineData("Pages/Probe.razor", "<KpiCard Title=\"@($\"Bursts in {Year}\")\" Value=\"@Value\" />")]
    [InlineData("Pages/Probe.razor", "<ScoreSummaryCard Title=\"@(IsGroup ? \"Average pairwise sync\" : \"Overlap\")\" ValuePercent=\"@Score\" />")]
    [InlineData("Pages/Probe.razor", "<PropertyColumn Title=\"Killer\" Property=\"@(row => row.KillerCount)\" Align=\"ColumnAlign.Right\" />")]
    [InlineData("Pages/Probe.razor", "<Column Title=\"Members reached\" TData=\"int\" Align=\"ColumnAlign.Right\">@context.Reach</Column>")]
    [InlineData("Pages/Probe.razor.cs", "CountStat(\"Turns answered\", stats => stats.TurnsCount),")]
    [InlineData("Pages/Probe.razor.cs", "BreakdownColumn.PerMember(\"Betweenness\", user => Betweenness(user), NumberFormat.Decimal3),")]
    [InlineData("Pages/Probe.razor.cs", "columnTitles: [\"Turns\", \"Median response\"],")]
    public void EachShape_FlagsAnUnexplainedJargonLabel(string path, string line) =>
        Unexplained([Sample(path, line)]).Should().ContainSingle();

    [Theory]
    [InlineData("Pages/Probe.razor", "<KpiCard Title=\"Longest burst\" Hint=\"@HintOf(MetricKey.RapidFire)\" Value=\"@Value\" />")]
    [InlineData("Pages/Probe.razor", "<MemberMatrix Title=\"Co-attendance matrix\" TitleHint=\"@CoAttendanceHint\" Model=\"@Matrix\" />")]
    [InlineData("Pages/Probe.razor", "<KpiCard Title=\"@TurnsTitle\" Value=\"@Value\" />")]
    [InlineData("Pages/Probe.razor", "<KpiCard Title=\"Messages\" Value=\"@Value\" />")]
    [InlineData("Pages/Probe.razor", "<GroupBreakdownTable Breakdown=\"@Breakdown\" BarValueAxisTitle=\"Monologues\" />")]
    [InlineData("Pages/Probe.razor.cs", "CountStat(\"Turns answered\", stats => stats.TurnsCount, tooltip: HintOf(MetricKey.Turn)),")]
    [InlineData("Pages/Probe.razor.cs", "CountStat(\"Mode\", s => s.ModeLength, tooltip: \"The most common message length, in characters.\"),")]
    [InlineData("Pages/Probe.razor.cs", "Stat(\"Duration coverage\", u => Coverage(u), DurationCoverageHint),")]
    [InlineData("Pages/Probe.razor.cs", "BreakdownColumn.PerMember(\"Betweenness\", user => Betweenness(user), NumberFormat.Decimal3, HintOf(MetricKey.Betweenness)),")]
    [InlineData("Pages/Probe.razor.cs", "CountStat(\"Returned\", stats => stats.ReturnedCount),")]
    public void ExplainedOrPlainLabels_PassTheGuard(string path, string line) =>
        Unexplained([Sample(path, line)]).Should().BeEmpty();

    [Fact]
    public void TagsAndCalls_AreReadWhole() =>
        Unexplained([
                Sample("Pages/Probe.razor",
                    "<KpiCard Title=\"Duration coverage\"",
                    "         Hint=\"@DurationCoverageHint\"",
                    "         Value=\"@Value\" />"),
                Sample("Pages/Probe.razor.cs",
                    "Stat(\"Writing effort (0–1)\", s => Effort(s),",
                    "    tooltip: HintOf(MetricKey.WritingEffort),",
                    "    magnitude: s => Effort(s)),"),
            ])
            .Should().BeEmpty();

    [Fact]
    public void ColumnTitleLists_AreExplainedByPosition() =>
        Unexplained([Sample("Pages/Probe.razor.cs",
                "var breakdown = GroupPresentationContext.FoldTopK(",
                "    ranked,",
                "    [\"Monologues\", \"Turns\", \"Longest\"],",
                "    TopK, rowFactory, othersCells);",
                "return breakdown with { ColumnHints = [HintOf(MetricKey.Monologue), null] };")])
            .Should().ContainSingle().Which.Should().Be(new Violation("src/Application/Pages/Probe.razor.cs", 3, "Turns"));

    private static IEnumerable<Violation> Unexplained(IEnumerable<SourceFile> files) =>
        from file in files
        where file.IsApplication
        let code = string.Join('\n', file.Code)
        from label in TitledTags(code).Concat(LabelledCalls(code)).Concat(ColumnTitleLists(code))
        where !label.IsExplained && Jargon.IsMatch(label.Text)
        select new Violation(file.RelativePath, LineIndexOf(code, label.Position) + 1, label.Text);

    // A KPI tile, a score card or a member matrix takes a hint for its title. A table column takes none: a column whose
    // title needs one puts it in a TitleTemplate with a HelpHint instead of a Title.
    private static IEnumerable<Label> TitledTags(string code)
    {
        foreach (Match opener in TitledTagOpener().Matches(code))
        {
            var tag = code[opener.Index..OpeningTagEnd(code, opener.Index + opener.Length)];
            if (TitleAttribute().Match(tag) is not { Success: true } title)
                continue;

            foreach (var text in TitleTexts(tag, title.Index + title.Length))
                yield return new(opener.Index + title.Index, text, HintAttribute().IsMatch(tag));
        }
    }

    private static IEnumerable<string> TitleTexts(string tag, int valueStart)
    {
        if (tag[valueStart] != '@')
            return [tag[valueStart..tag.IndexOf('"', valueStart)]];

        return tag[valueStart + 1] == '(' ? LiteralTextsIn(tag, valueStart + 1) : [];
    }

    // The label is the first argument; a later one naming a hint or a tooltip explains it.
    private static IEnumerable<Label> LabelledCalls(string code)
    {
        foreach (Match call in LabelledCall().Matches(code))
        {
            var label = call.Groups["label"];
            int argumentsEnd = MatchingClose(code, call.Groups["open"].Index, '(', ')');
            yield return new(label.Index, LiteralText(label.Value),
                HintArgument().IsMatch(code.AsSpan(label.Index + label.Length, argumentsEnd - label.Index - label.Length)));
        }
    }

    // A breakdown built by FoldTopK names its columns in a list of literals and explains them by position in the
    // ColumnHints given before the next such list.
    private static IEnumerable<Label> ColumnTitleLists(string code)
    {
        var lists = ColumnTitleList().Matches(code);
        for (int index = 0; index < lists.Count; index++)
        {
            var titles = lists[index].Groups["titles"];
            int searchFrom = titles.Index + titles.Length;
            int searchTo = index + 1 < lists.Count ? lists[index + 1].Index : code.Length;
            var hints = ColumnHintsList().Match(code, searchFrom, searchTo - searchFrom) is { Success: true } match
                ? TopLevelItems(match.Groups["hints"].Value)
                : [];

            var literals = StringLiteral().Matches(titles.Value);
            for (int position = 0; position < literals.Count; position++)
            {
                bool hinted = position < hints.Count && hints[position] != "null";
                yield return new(titles.Index + literals[position].Index, LiteralText(literals[position].Value), hinted);
            }
        }
    }

    private static IReadOnlyList<string> TopLevelItems(string list)
    {
        var items = new List<string>();
        int depth = 0, start = 0;
        for (int position = 0; position < list.Length; position++)
        {
            switch (list[position])
            {
                case '(' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    depth--;
                    break;
                case ',' when depth == 0:
                    items.Add(list[start..position].Trim());
                    start = position + 1;
                    break;
            }
        }

        items.Add(list[start..].Trim());
        return items;
    }

    [GeneratedRegex("""<(?:KpiCard|ScoreSummaryCard|MemberMatrix|Column|PropertyColumn)\b""")]
    private static partial Regex TitledTagOpener();

    [GeneratedRegex("""\bTitle\s*=\s*["]""")]
    private static partial Regex TitleAttribute();

    [GeneratedRegex("""\b(?:Title)?Hint\s*=""")]
    private static partial Regex HintAttribute();

    [GeneratedRegex("""\b(?:(?:Count|Duration|Day)?Stat|BreakdownColumn\.\w+)(?<open>\()\s*(?<label>\$?"(?:[^"\\\r\n]|\\.)*["])""")]
    private static partial Regex LabelledCall();

    [GeneratedRegex("""\b(?:tooltip|hint)\s*:|Hint""")]
    private static partial Regex HintArgument();

    [GeneratedRegex("""(?:\bcolumnTitles:\s*|\bColumnTitles\s*=\s*|\bFoldTopK\(\s*\w+,\s*)\[(?<titles>[^\]]*)\]""")]
    private static partial Regex ColumnTitleList();

    [GeneratedRegex("""\bColumnHints\s*=\s*\[(?<hints>[^\]]*)\]""")]
    private static partial Regex ColumnHintsList();

    private sealed record Label(int Position, string Text, bool IsExplained);

    private sealed record AllowedLabel(string File, string Label, string Reason) : IAllowed<Violation>
    {
        public static IEnumerable<AllowedLabel> In(string file, string reason, params string[] labels) =>
            labels.Select(label => new AllowedLabel(file, label, reason));

        public bool Excuses(Violation violation) => violation.File == File && violation.Fragment == Label;
    }
}

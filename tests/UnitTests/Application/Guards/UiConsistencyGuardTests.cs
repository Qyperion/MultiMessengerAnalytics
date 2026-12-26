using AwesomeAssertions;

using System.Text;
using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Guards.SourceScan;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

public partial class UiConsistencyGuardTests
{
    public enum Rule
    {
        NumberFormatBypass,
        BareCounter,
        DateWithoutCulture,
        ThreeDots,
        ArrowBetweenDates,
        TitleCase,
        ConstantInlineStyle,
        SpaceAfterComparisonSign,
        CultureNumberInCss,
        ValueColumnWithoutAlign,
        PagerNotShared,
        StraightQuotes,
    }

    private static readonly Allowlist<AllowedViolation, RuleViolation> Allowlist = new(
    [
        new("src/Application/Models/RegionalFormatOption.cs", Rule.NumberFormatBypass,
            "The regional format sample shows the culture being picked, not the display culture."),
        new("src/Application/Pages/StatisticTabs/WritingAnalysisTab.razor.cs", Rule.ThreeDots,
            "The label names the three-dot punctuation run the metric counts."),
        new("src/Application/Models/PairStatRows.cs", Rule.ThreeDots,
            "The label names the three-dot punctuation run the metric counts."),
        new("src/Application/Pages/StatisticTabs/InfluenceTrendsTab.razor.cs", Rule.ArrowBetweenDates,
            "The arrow is a move from the previous period to the latest one, not a range of dates."),
        new("src/Application/Navigation/StatTabLinks.cs", Rule.ArrowBetweenDates,
            "The arrow leads from a tab to its nested tab, as the in-text pointers write it, not between dates."),
        new("src/Application/Components/Charts/InteractionChord.razor.cs", Rule.ArrowBetweenDates,
            "The arrow runs from the member who replied or mentioned to the one addressed, not between dates."),
        new("src/Application/Charting/EChartSaving.cs", Rule.StraightQuotes,
            "The quotes belong to a font family name in a CSS font stack, not to text a reader sees."),
        new("src/Application/Pages/StatisticTabs/DebugTab.razor", Rule.BareCounter,
            "The Debug tab shows every field of a message as the analysis holds it."),
        new("src/Application/Pages/ChannelTabs/ChannelDebugTab.razor", Rule.BareCounter,
            "The Debug tab shows every field of a post as the analysis holds it."),
    ]);

    private static readonly string[] ProperNouns = ["Year Wrapped", "MultiMessenger Analytics", "Telegram"];

    private const string SharedPagerMarkup = "src/Application/Components/Visual/TablePagination.razor";

    [Fact]
    public void Numbers_GoThroughNumberFormat() => AssertClean(Rule.NumberFormatBypass);

    [Fact]
    public void Counters_AreNotPrintedBare() => AssertClean(Rule.BareCounter);

    [Fact]
    public void Dates_NameTheirCulture() => AssertClean(Rule.DateWithoutCulture);

    [Fact]
    public void Ellipsis_IsOneCharacter() => AssertClean(Rule.ThreeDots);

    [Fact]
    public void DateRanges_TakeADashNotAnArrow() => AssertClean(Rule.ArrowBetweenDates);

    [Fact]
    public void Titles_AreInSentenceCase() => AssertClean(Rule.TitleCase);

    [Fact]
    public void InlineStyles_CarryNoConstantFontSizeOrColor() => AssertClean(Rule.ConstantInlineStyle);

    [Fact]
    public void ComparisonSigns_TouchTheirNumber() => AssertClean(Rule.SpaceAfterComparisonSign);

    [Fact]
    public void CssNumbers_AreInvariant() => AssertClean(Rule.CultureNumberInCss);

    [Fact]
    public void NumberAndDateColumns_DeclareTheirAlignment() => AssertClean(Rule.ValueColumnWithoutAlign);

    [Fact]
    public void PagedTables_ShowTheSharedPager() => AssertClean(Rule.PagerNotShared);

    [Fact]
    public void QuotedWords_TakeTypographicQuotes() => AssertClean(Rule.StraightQuotes);

    [Fact]
    public void Scan_ReadsTheApplicationSources() =>
        Repository.Should()
            .Contain(file => file.RelativePath == "src/Application/Utilities/NumberFormat.cs").And
            .Contain(file => file.RelativePath == "src/Domain/DataAnalysis/StatisticsConstants.cs").And
            .Contain(file => file.IsRazor).And
            .NotContain(file => file.RelativePath.Contains("/obj/") || file.RelativePath.Contains("/bin/"));

    [Fact]
    public void EveryAllowlistEntry_StillExcusesAViolation() =>
        Allowlist.Stale(Enum.GetValues<Rule>().SelectMany(RuleViolations))
            .Should().BeEmpty("an entry whose file no longer breaks its rule is stale");

    [Theory]
    [InlineData(Rule.NumberFormatBypass, "<span>@count.ToString(\"N0\", DisplayCulture)</span>")]
    [InlineData(Rule.NumberFormatBypass, "<span>@($\"{share:F1}%\")</span>")]
    [InlineData(Rule.BareCounter, "<span class=\"reaction-count\">@reaction.Count</span>")]
    [InlineData(Rule.BareCounter, "    Showing top 15 of @DistinctSourceCount sources.")]
    [InlineData(Rule.BareCounter, "<li>…and @(Names.Count - Cap) more</li>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@date.ToString(\"d\")</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@($\"since {date:g}\")</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@time.ToString(\"yyyy-MM-dd HH:mm:ss\")</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@($\"at {time:HH:mm}\")</span>")]
    [InlineData(Rule.DateWithoutCulture, "<PropertyColumn Property=\"@(c => c.Date)\" Format=\"yyyy-MM-dd HH:mm\" Sortable />")]
    [InlineData(Rule.ThreeDots, "<span>Loading...</span>")]
    [InlineData(Rule.ArrowBetweenDates, "<span>@($\"{first} → {last}\")</span>")]
    [InlineData(Rule.TitleCase, "<Card Title=\"Messages With Text\">")]
    [InlineData(Rule.TitleCase, "<Modal Title=\"@(\"Delete Account Data\")\">")]
    [InlineData(Rule.ConstantInlineStyle, "<span style=\"font-size: 1.1em;\">x</span>")]
    [InlineData(Rule.ConstantInlineStyle, "<h1 style=\"margin: 0; color: red\">Error</h1>")]
    [InlineData(Rule.SpaceAfterComparisonSign, "<span>@(\"Quick edits (< 1 min)\")</span>")]
    [InlineData(Rule.SpaceAfterComparisonSign, "<span>Late edits (≥ 60 min)</span>")]
    [InlineData(Rule.CultureNumberInCss, "<div style=\"@($\"height: {height:0.#}%;\")\"></div>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<Column Title=\"Bursts\" TData=\"int\" DataIndex=\"Bursts\">@context.Bursts</Column>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<Column Title=\"Last\" TData=\"DateTime?\" DataIndex=\"Last\" Sortable>@LastOf(context)</Column>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<PropertyColumn Title=\"Days\" Property=\"@(row => row.Days)\">@Integer(context.Days)</PropertyColumn>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<PropertyColumn Title=\"Share\" Property=\"@(c => NumberFormat.PercentValue(c.Share))\" />")]
    [InlineData(Rule.PagerNotShared, "<Table TItem=\"Row\" DataSource=\"@Rows\" PageSize=\"10\"><PropertyColumn Property=\"@(r => r.Name)\" /></Table>")]
    [InlineData(Rule.PagerNotShared, "<Table TItem=\"Row\" DataSource=\"@Rows\"><PaginationTemplate><Pagination Total=\"@Rows.Count\" /></PaginationTemplate></Table>")]
    [InlineData(Rule.PagerNotShared, "<Pagination Total=\"@Total\" PageSize=\"@PageSize\" OnChange=\"HandlePageChange\" />")]
    [InlineData(Rule.PagerNotShared, "<Table TItem=\"Row\" DataSource=\"@Rows\" PageSize=\"10\" HidePagination=\"@(Rows.Count <= 10)\"><PropertyColumn Property=\"@(r => r.Name)\" /></Table>")]
    [InlineData(Rule.StraightQuotes, "<span>@(\"\\\"Answers given\\\" counts replies\")</span>")]
    [InlineData(Rule.StraightQuotes, "<div class=\"stat-note\">A chat \"goes quiet\" the year it last spoke.</div>")]
    [InlineData(Rule.StraightQuotes, "    with the rest folded into \"Others\").")]
    [InlineData(Rule.StraightQuotes, "    New chats appear the year of their first message; a chat \"goes quiet\" the year it last spoke")]
    [InlineData(Rule.StraightQuotes, "    \"All\" line to keep the chart legible.")]
    [InlineData(Rule.StraightQuotes, "<span>@(\"Counts messages that contain '?' at the end\")</span>")]
    [InlineData(Rule.StraightQuotes, "<span>@(\"A message that ends in '…'\")</span>")]
    [InlineData(Rule.StraightQuotes, "<Tag Hint=\"@(\"Counts '?' here\")\" />")]
    public void EachRule_FlagsItsSample(Rule rule, string line) =>
        Scan(rule, [Sample("Pages/Probe.razor", "@page \"/probe\"", line)])
            .Should().ContainSingle().Which.ToString().Should().StartWith("src/Application/Pages/Probe.razor:2: ");

    [Theory]
    [InlineData(Rule.NumberFormatBypass, "<div style=\"width: @share.ToString(\"F1\", CultureInfo.InvariantCulture)%\"></div>")]
    [InlineData(Rule.NumberFormatBypass, "@* count.ToString(\"N0\") skipped NumberFormat *@")]
    [InlineData(Rule.NumberFormatBypass, "<span>@($\"{hour:D2}:00\")</span>")]
    [InlineData(Rule.BareCounter, "<span>@NumberFormat.Integer(reaction.Count)</span>")]
    [InlineData(Rule.BareCounter, "<Table DataSource=\"@Rows\" PageSize=\"@Rows.Count\" Total=\"@(Rows.Count + 1)\" />")]
    [InlineData(Rule.BareCounter, "<Table @key=\"@comparison.Chats.Count\" TItem=\"Row\" />")]
    [InlineData(Rule.BareCounter, "<b>@(CallsCount > 0 ? NumberFormat.Integer(CallsCount) : Placeholder.Missing)</b>")]
    [InlineData(Rule.BareCounter, "<b>@row.MessagesCount.HasValue</b>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@date.ToString(\"d\", DisplayCulture)</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@DateFormat.Day(date)</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@time.ToString(\"yyyy-MM-dd HH:mm\", CultureInfo.InvariantCulture)</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@duration.ToString(@\"hh\\:mm\")</span>")]
    [InlineData(Rule.DateWithoutCulture, "<span>@($\"{hour:00}:00\")</span>")]
    [InlineData(Rule.DateWithoutCulture, "<DatePicker Format=\"@DatePickerFormat.ShortDate\" />")]
    [InlineData(Rule.ThreeDots, "<span>Loading…</span>")]
    [InlineData(Rule.ArrowBetweenDates, "<span>Time → Date statistics</span>")]
    [InlineData(Rule.TitleCase, "<Card Title=\"Open Year Wrapped\">")]
    [InlineData(Rule.TitleCase, "<Card Title=\"Telegram API log\">")]
    [InlineData(Rule.TitleCase, "<Modal Title=\"@(\"Delete this account's data?\")\">")]
    [InlineData(Rule.TitleCase, "<Card Title=\"@(IsGroup ? \"Members\" : \"Participants\")\">")]
    [InlineData(Rule.ConstantInlineStyle, "<span style=\"color: @MemberColor; font-size: @(size)px\">x</span>")]
    [InlineData(Rule.SpaceAfterComparisonSign, "@if (count < 5 && share > 0.5) { <span>(<1 min)</span> }")]
    [InlineData(Rule.CultureNumberInCss, "<div style=\"@($\"height: {height}px;\")\"></div>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<Column Title=\"Bursts\" TData=\"int\" Align=\"ColumnAlign.Right\">@context.Bursts</Column>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<Column Title=\"Member\" TData=\"string\">@context.Name</Column>")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<PropertyColumn Title=\"Host\" Property=\"@(c => c.Host)\" Sortable />")]
    [InlineData(Rule.ValueColumnWithoutAlign, "<Columns><PropertyColumn Title=\"Days\" Property=\"@(row => row.Days)\" Align=\"ColumnAlign.Right\" /></Columns>")]
    [InlineData(Rule.PagerNotShared, "<Table TItem=\"Row\" DataSource=\"@Rows\" HidePagination=\"true\"><PropertyColumn Property=\"@(r => r.Name)\" /></Table>")]
    [InlineData(Rule.PagerNotShared, "<Table TItem=\"Row\"><ChildContent /><PaginationTemplate Context=\"pager\"><TablePagination Total=\"@pager.Total\" /></PaginationTemplate></Table>")]
    [InlineData(Rule.StraightQuotes, "<div class=\"stat-note\">A chat “goes quiet” the year it last spoke.</div>")]
    [InlineData(Rule.StraightQuotes, "    of @NumberFormat.Quantity(InGroup.AuthorsCount, \"member\") by messages")]
    [InlineData(Rule.StraightQuotes, "<PropertyColumn Title=\"Host\" Property=\"@(c => c.Host)\" Sortable />")]
    [InlineData(Rule.StraightQuotes, "    Navigation.NavigateTo(\"/global\");")]
    [InlineData(Rule.StraightQuotes, "<div class=\"wrapped-cover-year\">@arrow @($\"{NumberFormat.Integer(Math.Abs(pct))}%\")</div>")]
    [InlineData(Rule.StraightQuotes, "<span>@date.ToString(\"HH:mm 'on' dddd\", DisplayCulture)</span>")]
    [InlineData(Rule.StraightQuotes, "<span>@(asked ? '?' : '.')</span>")]
    [InlineData(Rule.StraightQuotes, "<span>@(\"Counts messages that contain “?” at the end\")</span>")]
    [InlineData(Rule.StraightQuotes, "<Tag Hint=\"@(\"Counts “?” here\")\" />")]
    public void EachRule_LeavesItsAllowedShapeAlone(Rule rule, string line) =>
        Scan(rule, [Sample("Pages/Probe.razor", "@page \"/probe\"", line)]).Should().BeEmpty();

    [Fact]
    public void ValueColumns_AreReadAsWholeTags() =>
        Scan(Rule.ValueColumnWithoutAlign, [Sample("Pages/Probe.razor",
                "<Column Title=\"Messages\" TData=\"int\" DataIndex=\"Messages\"",
                "        Align=\"ColumnAlign.Right\" Sortable>@context.Messages</Column>",
                "<Column Title=\"Last\" TData=\"DateTime?\" DataIndex=\"Last\"",
                "        SorterCompare=\"@((a, b) => Nullable.Compare(a, b))\" Sortable>@context.Last</Column>")])
            .Should().ContainSingle().Which.Line.Should().Be(3);

    [Fact]
    public void Tables_AreReadAsWholeElements_WithTheirOwnPagerOnly() =>
        Scan(Rule.PagerNotShared, [Sample("Pages/Probe.razor",
                "<Table TItem=\"Host\" DataSource=\"@Hosts\"",
                "       Size=\"@TableSize.Small\">",
                "    <ExpandTemplate>",
                "        <Table DataSource=\"@context.Links\">",
                "            <PaginationTemplate Context=\"pager\"><TablePagination Total=\"@pager.Total\" /></PaginationTemplate>",
                "        </Table>",
                "    </ExpandTemplate>",
                "</Table>")])
            .Should().ContainSingle().Which.Line.Should().Be(1);

    [Fact]
    public void Code_IsCheckedOnlyInItsStringLiterals_ForThreeDots() =>
        Scan(Rule.ThreeDots, [Sample("Models/Probe.cs", "var label = \"Wait...\";", "Log.Debug(\"Starting\"); // TODO...")])
            .Should().ContainSingle().Which.Line.Should().Be(1);

    [Fact]
    public void CodeBehind_IsCheckedOnlyForEscapedQuotesInItsStringLiterals() =>
        Scan(Rule.StraightQuotes, [Sample("Pages/Probe.razor.cs",
                "var note = \"\\\"Answers given\\\" counts replies\";",
                "var label = \"Answers given\";",
                "if (kind is \"group\") return;")])
            .Should().ContainSingle().Which.Line.Should().Be(1);

    [Fact]
    public void CodeBehind_FlagsASymbolInStraightSingleQuotes_OnlyInText() =>
        Scan(Rule.StraightQuotes, [Sample("Pages/Probe.razor.cs",
                "var help = \"Counts messages that contain '?' at the end.\";",
                "Log.Information(\"Step '{StepName}' started\", name);",
                "Log.Warning(\"Unexpected '?' in {Name}\", name);",
                "throw new InvalidOperationException(\"Unexpected '?' at the end\");",
                "var mark = asked ? '?' : '.';",
                "var note = $\"{(asked ? '?' : '.')} ends it\";",
                "Formatter = ApexFormatterJs.Number(\"regionalFormat.numberUpTo(val * 100, 0) + '%'\"),")])
            .Should().ContainSingle().Which.Line.Should().Be(1);

    [Fact]
    public void DomainBucketLabels_AreCheckedForSpacedComparisonSigns() =>
        Scan(Rule.SpaceAfterComparisonSign,
                [new SourceFile("src/Domain/DataAnalysis/StatisticsConstants.cs", ["    public const string Short = \"< 1 h\";"])])
            .Should().ContainSingle();

    private static void AssertClean(Rule rule) => Allowlist.Unexcused(RuleViolations(rule)).Should().BeEmpty();

    private static IEnumerable<RuleViolation> RuleViolations(Rule rule) =>
        Scan(rule, Repository).Select(violation => new RuleViolation(rule, violation));

    private static IEnumerable<Violation> Scan(Rule rule, IEnumerable<SourceFile> files) =>
        from file in files
        where Covers(rule, file)
        from index in BreakingLines(rule, file)
        select new Violation(file.RelativePath, index + 1, Fragment(file.Lines[index]));

    private static IEnumerable<int> BreakingLines(Rule rule, SourceFile file) => rule switch
    {
        Rule.ValueColumnWithoutAlign => UnalignedValueColumnLines(file),
        Rule.PagerNotShared => UnsharedPagerLines(file).Distinct(),
        _ => Enumerable.Range(0, file.Code.Length).Where(index => Breaks(rule, file, file.Code[index])),
    };

    private static bool Covers(Rule rule, SourceFile file) => rule switch
    {
        Rule.SpaceAfterComparisonSign => true,
        _ when !file.IsApplication => false,
        Rule.NumberFormatBypass => file.RelativePath != "src/Application/Utilities/NumberFormat.cs",
        Rule.ConstantInlineStyle or Rule.ValueColumnWithoutAlign or Rule.PagerNotShared or Rule.BareCounter => file.IsRazor,
        _ => true,
    };

    private static bool Breaks(Rule rule, SourceFile file, string code) => rule switch
    {
        Rule.NumberFormatBypass => BypassesNumberFormat(code),
        Rule.BareCounter => BareCounter().IsMatch(code),
        Rule.DateWithoutCulture => FormatsDateWithoutCulture(code),
        Rule.ThreeDots => file.IsRazor
            ? code.Contains("...", StringComparison.Ordinal)
            : StringLiteral().Matches(code).Any(literal => literal.Value.Contains("...", StringComparison.Ordinal)),
        Rule.ArrowBetweenDates => code.Contains("} → {", StringComparison.Ordinal),
        Rule.TitleCase => TitleTexts(code).Any(IsTitleCase),
        Rule.ConstantInlineStyle => StyleAttribute().Matches(code).Any(style => HasConstantFontSizeOrColor(style.Groups["css"].Value)),
        Rule.SpaceAfterComparisonSign => SpacedComparisonSign().IsMatch(code),
        Rule.CultureNumberInCss => !code.Contains("InvariantCulture", StringComparison.Ordinal)
            && CssNumericValue().Matches(code).Any(value => FormatsANumber(value.Groups["value"].Value)),
        Rule.StraightQuotes => QuotesWithStraightMarks(file, code),
        _ => throw new ArgumentOutOfRangeException(nameof(rule)),
    };

    private static bool BypassesNumberFormat(string code) =>
        ToStringCall().Matches(code).Any(call =>
            NumericFormat().IsMatch(call.Groups["format"].Value)
            && !call.Groups["provider"].Value.Contains("InvariantCulture", StringComparison.Ordinal))
        || (!code.Contains("InvariantCulture", StringComparison.Ordinal)
            && FormatHole().Matches(code).Any(hole => NumericFormat().IsMatch(hole.Groups["format"].Value)));

    // A custom pattern's ":" and "/" are the culture's separators, so "HH:mm" without a provider reads "14.05" under a
    // culture whose time separator is "."; an AntDesign column Format formats with a culture cached on first use.
    private static bool FormatsDateWithoutCulture(string code) =>
        DateToStringWithoutProvider().IsMatch(code)
        || CustomDatePatternWithoutProvider().IsMatch(code)
        || LiteralColumnDateFormat().IsMatch(code)
        || (!code.Contains("Culture", StringComparison.Ordinal)
            && FormatHole().Matches(code).Any(hole =>
                StandardDateFormat().IsMatch(hole.Groups["format"].Value) || CultureSeparator().IsMatch(hole.Groups["format"].Value)));

    // A title set with a bare @Name holds no literal to read.
    private static IEnumerable<string> TitleTexts(string code) =>
        TitleAttribute().Matches(code).Select(title => title.Groups["text"].Value)
            .Concat(TitleExpression().Matches(code).SelectMany(title => LiteralTextsIn(code, title.Groups["open"].Index)));

    private static bool IsTitleCase(string title)
    {
        var afterFirstWord = string.Join(' ', title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1));
        var withoutProperNouns = ProperNouns.Aggregate(afterFirstWord, (text, noun) => text.Replace(noun, string.Empty, StringComparison.Ordinal));
        return withoutProperNouns.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(word => CapitalizedWord().IsMatch(word)) >= 2;
    }

    private static bool HasConstantFontSizeOrColor(string css) =>
        css.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(declaration => declaration.Split(':', 2))
            .Where(parts => parts.Length == 2 && !parts[1].Contains('@') && !parts[1].Contains('{'))
            .Select(parts => (Property: parts[0].Trim().ToLowerInvariant(), Value: parts[1].Trim()))
            .Any(declaration =>
                (declaration.Property == "font-size" && declaration.Value.Length > 0 && (char.IsDigit(declaration.Value[0]) || declaration.Value[0] == '.'))
                || ((declaration.Property == "color" || declaration.Property.EndsWith("-color", StringComparison.Ordinal)) && declaration.Value.Length > 0));

    // In code a quote is text only when escaped inside a string literal, or when it is a straight single quote around a
    // symbol in a literal that no log or exception reads; in markup, inside a text node or on a line of prose, once the
    // Razor expressions (and the C# strings in them) are taken out.
    private static bool QuotesWithStraightMarks(SourceFile file, string code)
    {
        var markup = file.IsRazor ? RazorExpression().Replace(code, string.Empty) : code;
        var literals = LiteralsOf(file, code, markup);
        if (literals.Any(literal => literal.Contains("\\\"", StringComparison.Ordinal)))
            return true;
        if (!LogOrException().IsMatch(code) && literals.Any(literal => QuotedSymbol().IsMatch(TextOf(literal))))
            return true;
        if (!file.IsRazor)
            return false;

        return TextNode().Matches(markup).Any(node => node.Groups["text"].Value.Contains('"'))
            || (ProseLine().IsMatch(markup) && markup.Contains('"'));
    }

    // Read across a whole Razor line, a literal in an attribute's expression (Hint="@("…")") pairs its quotes with the
    // attribute's, so each expression is read on its own and the markup around them apart.
    private static List<string> LiteralsOf(SourceFile file, string code, string markup) => file.IsRazor
        ? [.. RazorExpression().Matches(code).Select(expression => expression.Value).Append(markup)
            .SelectMany(part => StringLiteral().Matches(part).Select(literal => literal.Value))]
        : [.. StringLiteral().Matches(code).Select(literal => literal.Value)];

    private static string TextOf(string literal) =>
        literal.StartsWith('$') ? InterpolationHole().Replace(literal, string.Empty) : literal;

    private static bool FormatsANumber(string cssValue) =>
        cssValue.Contains(".ToString(", StringComparison.Ordinal) || FormatHole().IsMatch(cssValue);

    // An opening tag often spans lines, so a column is read as a whole tag. A PropertyColumn's type is inferred, so
    // besides a declared TData/TProp a column counts as a value column when its property or its cell is a number format.
    private static IEnumerable<int> UnalignedValueColumnLines(SourceFile file)
    {
        var code = string.Join('\n', file.Code);
        foreach (Match opener in ColumnOpener().Matches(code))
        {
            int tagEnd = OpeningTagEnd(code, opener.Index + opener.Length);
            var tag = code[opener.Index..tagEnd];
            if (AlignAttribute().IsMatch(tag))
                continue;

            var cell = tag.EndsWith("/>", StringComparison.Ordinal) ? string.Empty : CellOf(code, tagEnd, opener.Groups["name"].Value);
            if (ValueColumnType().IsMatch(tag) || FormattedNumberProperty().IsMatch(tag) || FormattedNumberCell().IsMatch(cell))
                yield return code.AsSpan(0, opener.Index).Count('\n');
        }
    }

    // A table that pages puts the shared TablePagination in its own PaginationTemplate — one inside a nested table's body
    // does not count — and an AntDesign Pagination appears nowhere but inside TablePagination.
    private static IEnumerable<int> UnsharedPagerLines(SourceFile file)
    {
        var code = string.Join('\n', file.Code);
        foreach (Match opener in TableOpener().Matches(code))
        {
            int tagEnd = OpeningTagEnd(code, opener.Index + opener.Length);
            var tag = code[opener.Index..tagEnd];
            if (tag.EndsWith("/>", StringComparison.Ordinal) || NeverPages().IsMatch(tag))
                continue;

            if (PagerTemplate().Match(OwnBody(code, tagEnd)) is not { Success: true } template
                || !template.Value.Contains("<TablePagination", StringComparison.Ordinal))
                yield return code.AsSpan(0, opener.Index).Count('\n');
        }

        if (file.RelativePath == SharedPagerMarkup)
            yield break;

        foreach (Match pager in BarePagination().Matches(code))
            yield return code.AsSpan(0, pager.Index).Count('\n');
    }

    // The table's body up to its matching </Table>, with the bodies of tables nested in it left out.
    private static string OwnBody(string code, int tagEnd)
    {
        var body = new StringBuilder();
        int depth = 1, position = tagEnd;
        while (position < code.Length)
        {
            var next = TableBoundary().Match(code, position);
            if (!next.Success)
                break;

            if (depth == 1)
                body.Append(code, position, next.Index - position);

            if (next.Value.StartsWith("</", StringComparison.Ordinal))
            {
                if (--depth == 0)
                    break;
                position = next.Index + next.Length;
                continue;
            }

            position = OpeningTagEnd(code, next.Index + next.Length);
            if (!code.AsSpan(0, position).EndsWith("/>", StringComparison.Ordinal))
                depth++;
        }

        return body.ToString();
    }

    private static string CellOf(string code, int tagEnd, string columnName)
    {
        int closer = code.IndexOf($"</{columnName}>", tagEnd, StringComparison.Ordinal);
        return closer < 0 ? string.Empty : code[tagEnd..closer];
    }

    [GeneratedRegex("""\.ToString\(\s*"(?<format>[^"]*)"\s*(?:,(?<provider>[^)]*))?\)""")]
    private static partial Regex ToStringCall();

    // By name alone: a member called …Count, printed as text or with a sum in brackets. An attribute's value is no text,
    // and a counter named otherwise, or put into a string in the code, is beyond a line scan.
    [GeneratedRegex("""(?<!["=])@(?:[\w.]+Count\b(?![(\[]|\.\w)|\([\w.]*Count\s*[-+*]\s*[\w.]+\))""")]
    private static partial Regex BareCounter();

    [GeneratedRegex("""\{[^{}"]+?:(?<format>[^{}"\s]+)\}""")]
    private static partial Regex FormatHole();

    [GeneratedRegex("""^(?:[NnEe]\d*|[Ff]\d+)$""")]
    private static partial Regex NumericFormat();

    [GeneratedRegex("""\.ToString\(\s*"[dDfFgGmMtTyY]"\s*\)""")]
    private static partial Regex DateToStringWithoutProvider();

    [GeneratedRegex("""^[dDfFgGmMtTyY]$""")]
    private static partial Regex StandardDateFormat();

    [GeneratedRegex("""\.ToString\(\s*"[^"]*(?<!\\)[:/][^"]*"\s*\)""")]
    private static partial Regex CustomDatePatternWithoutProvider();

    [GeneratedRegex("""\bFormat\s*=\s*"[^"@]*[:/][^"@]*["]""")]
    private static partial Regex LiteralColumnDateFormat();

    [GeneratedRegex("""(?<!\\)[:/]""")]
    private static partial Regex CultureSeparator();

    [GeneratedRegex("""@(?:\((?>[^()]+|\((?<depth>)|\)(?<-depth>))*(?(depth)(?!))\)|[\w.]+(?:\((?>[^()]+|\((?<depth>)|\)(?<-depth>))*(?(depth)(?!))\))?)""")]
    private static partial Regex RazorExpression();

    [GeneratedRegex(""">(?<text>[^<>]*)<""")]
    private static partial Regex TextNode();

    [GeneratedRegex("""^\s*(?:"(?=[A-Za-z])|[A-Za-z(])[^<>={}]*(?<!;)\s*$""")]
    private static partial Regex ProseLine();

    // A symbol joined on with "+" belongs to a JavaScript formatter's code, not to text.
    [GeneratedRegex("""(?<=[^+]\s)'[^\p{L}\p{N}\s{}']{1,3}'(?=[\s\p{P}])""")]
    private static partial Regex QuotedSymbol();

    [GeneratedRegex("""(?:\bLog\w*|\b_?[lL]ogger)(?:\.\w+)?\(|\bthrow\b|Exception\(""")]
    private static partial Regex LogOrException();

    [GeneratedRegex("""\{[^{}]*\}""")]
    private static partial Regex InterpolationHole();

    [GeneratedRegex("""\b(?:Title|Header)\s*=\s*"(?<text>[^"@{}]+)["]""")]
    private static partial Regex TitleAttribute();

    [GeneratedRegex("""\b(?:Title|Header)\s*=\s*"@(?<open>\()""")]
    private static partial Regex TitleExpression();

    [GeneratedRegex("""^[A-Z][a-z]""")]
    private static partial Regex CapitalizedWord();

    [GeneratedRegex("""\bstyle\s*=\s*"(?<css>[^"]*)["]""", RegexOptions.IgnoreCase)]
    private static partial Regex StyleAttribute();

    [GeneratedRegex("""(?:(?<=["(])[<>]|[≥≤]) (?=[\d{@])""")]
    private static partial Regex SpacedComparisonSign();

    [GeneratedRegex("""\b(?:width|height|min-width|max-width|min-height|max-height|left|right|top|bottom|opacity|font-size|flex-basis|gap)\s*:\s*(?<value>[^;"]*)""")]
    private static partial Regex CssNumericValue();

    [GeneratedRegex("""<(?<name>Column|PropertyColumn)\b""")]
    private static partial Regex ColumnOpener();

    [GeneratedRegex("""\bAlign\s*=""")]
    private static partial Regex AlignAttribute();

    [GeneratedRegex("""<Table\b""")]
    private static partial Regex TableOpener();

    [GeneratedRegex("""<Table\b|</Table>""")]
    private static partial Regex TableBoundary();

    // Hidden on a condition is not hidden: once the condition fails, the table shows AntDesign's own pager.
    [GeneratedRegex("""\bHidePagination(?:\s*=\s*"true"|(?=[\s>]))""")]
    private static partial Regex NeverPages();

    [GeneratedRegex("""<PaginationTemplate\b.*?</PaginationTemplate>""", RegexOptions.Singleline)]
    private static partial Regex PagerTemplate();

    [GeneratedRegex("""<Pagination\b""")]
    private static partial Regex BarePagination();

    [GeneratedRegex("""\bT(?:Data|Prop)\s*=\s*"(?:int|long|short|double|float|decimal|TimeSpan|DateTime|DateTimeOffset|DateOnly|TimeOnly|ByteSize)\??["]""")]
    private static partial Regex ValueColumnType();

    [GeneratedRegex("""\bProperty\s*=\s*"[^"]*\bNumberFormat\.""")]
    private static partial Regex FormattedNumberProperty();

    [GeneratedRegex("""^\s*@(?:NumberFormat\.\w+|Integer|Count|Compact)\(""")]
    private static partial Regex FormattedNumberCell();

    private sealed record RuleViolation(Rule Rule, Violation Violation)
    {
        public override string ToString() => Violation.ToString();
    }

    private sealed record AllowedViolation(string File, Rule Rule, string Reason) : IAllowed<RuleViolation>
    {
        public bool Excuses(RuleViolation found) => found.Rule == Rule && found.Violation.File == File;
    }
}

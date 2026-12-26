using ApexCharts;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class WordComparisonTabTests
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public void ExclusiveWords_SkipWordsShorterThanTheWordListThreshold()
    {
        // Arrange
        var stats = PrivateDialog("д ок завтра", "привет");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, stats);

        // Assert
        ExclusiveWords(tab).Should().BeEquivalentTo("завтра", "привет");
    }

    [Fact]
    public void WordRankings_LeaveCommonWordsOut_ByDefault()
    {
        // Arrange
        var stats = PrivateDialog("чтобы завтра 2024", "это привет 5");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, stats);

        // Assert
        ExclusiveWords(tab).Should().BeEquivalentTo("завтра", "привет");
        ComparedWords(tab).Should().BeEquivalentTo("завтра", "привет");
    }

    [Fact]
    public void WordRankings_KeepCommonWords_WhenTheUserShowsThem()
    {
        // Arrange
        var stats = PrivateDialog("чтобы завтра 2024", "это привет 5");
        var appState = new ScopedAppState { Settings = UserSettings.ShowCommonWords };
        var tab = TestCircuit.Inject(new WordComparisonTabComponent(), appState);

        // Act
        Drive(tab, stats);

        // Assert
        ExclusiveWords(tab).Should().BeEquivalentTo("завтра", "чтобы", "привет", "это", "2024");
        ComparedWords(tab).Should().BeEquivalentTo("завтра", "чтобы", "привет", "это", "2024");
    }

    [Fact]
    public void Private_MirrorsTheComparedWords_OnePersonPerSide_InTheRankedOrder()
    {
        // Arrange
        var stats = PrivateDialog("завтра завтра привет", "привет погода");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, stats);

        // Assert
        var items = GetMember<IReadOnlyList<UserComparisonChartItem>>(tab, "WordComparisonChartItems");
        var bars = GetMember<MirroredBars>(tab, "WordComparisonBars");
        bars.Left.Name.Should().NotBe(bars.Right.Name);
        bars.Left.Points.Select(point => point.Category).Should().Equal(items.Select(item => item.Category).Distinct());
        bars.Right.Points.Select(point => point.Category).Should().Equal(bars.Left.Points.Select(point => point.Category));
        bars.Left.Points.Concat(bars.Right.Points).Sum(point => point.Value).Should().Be(items.Sum(item => item.Count));
        GetMember<MirroredBars>(tab, "WordComparisonBars").Should().BeSameAs(bars);
    }

    [Fact]
    public void ComparedWords_CountAWordPastTheCutOfTheOtherSidesList()
    {
        // Arrange
        const int distinctWords = StatisticsConstants.Words.MaxTopItems + 200;
        var rich = string.Join(' ', Enumerable.Range(0, distinctWords).Select(i => $"слово{i}"));
        var stats = PrivateDialog([rich, "sunshine", rich, "sunshine", rich, "sunshine", rich, "sunshine", "sunshine", "sunshine"]);
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, stats);

        // Assert
        stats.UsersStatistics.Single(user => user.User?.Id == "1").WordsStatistics.WordsCounts
            .Should().NotContain(word => word.Word == "sunshine", "the list is cut before it");
        GetMember<IReadOnlyList<UserComparisonChartItem>>(tab, "WordComparisonChartItems")
            .Where(item => item.Category == "sunshine").Select(item => item.Count).Should().Equal(1, 5);
    }

    [Fact]
    public void ComparedWords_OfEqualUse_StandInOrdinalOrder_WhoeverUsedThem()
    {
        // Arrange
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, PrivateDialog("погода завтра", "привет вечер"));

        // Assert
        GetMember<IReadOnlyList<UserComparisonChartItem>>(tab, "WordComparisonChartItems")
            .Select(item => item.Category).Distinct().Should().Equal("вечер", "завтра", "погода", "привет");
    }

    [Fact]
    public void Group_ComparesNoTwoUsers_AndRanksTheMembersInstead()
    {
        // Arrange
        var stats = Analyses.Group(30, serviceMessages: true);
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, stats);

        // Assert
        GetMember<bool>(tab, "HasUserComparison").Should().BeFalse();
        GetMember<IReadOnlyList<UserComparisonChartItem>>(tab, "WordComparisonChartItems").Should().BeEmpty();
        typeof(WordComparisonTabComponent).GetProperty("WordComparisonBars", MemberFlags)!.GetValue(tab).Should().BeNull();
        GetMember<IReadOnlyList<ExclusiveWordsRow>>(tab, "ExclusiveWordsRows").Should().BeEmpty();
        GetMember<GroupBreakdown>(tab, "WordsBreakdown").HasRows.Should().BeTrue();
    }

    [Fact]
    public void Group_LengthDistribution_DrawsAllAndTheTopMembers_WithAColorEach()
    {
        // Arrange
        var stats = Analyses.Group(30, serviceMessages: true);
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, stats);

        // Assert
        var series = GetMember<IReadOnlyList<ChartSeries>>(tab, "LengthDistributionSeries");
        series.Should().HaveCount(GroupPresentationContext.DefaultTopK + 1);
        series[0].UserId.Should().BeNull();
        GetMember<ApexChartOptions<ChartPoint>>(tab, "LengthDistributionOptions").Colors.Should().HaveCount(series.Count);
    }

    [Fact]
    public void Private_LengthDistribution_KeepsAllAndBothUsers_AtEitherScale()
    {
        // Arrange
        var stats = PrivateDialog("завтра будет", "привет");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());
        Drive(tab, stats);

        // Act
        var countSeries = GetMember<IReadOnlyList<ChartSeries>>(tab, "LengthDistributionSeries");
        SetMember(tab, "LengthDistributionScale", DistributionScaleMode.Percent);
        var percentSeries = GetMember<IReadOnlyList<ChartSeries>>(tab, "LengthDistributionSeries");

        // Assert
        countSeries.Should().HaveCount(3);
        percentSeries.Should().BeSameAs(stats.BaseChartStatistics.WordsLengthDistributionByPercentChart);
        GetMember<ApexChartOptions<ChartPoint>>(tab, "LengthDistributionOptions").Should().BeSameAs(
            typeof(WordComparisonTabComponent).GetField("WordsDistributionByPercentOptions", MemberFlags)!.GetValue(tab));
    }

    [Fact]
    public void LengthDistribution_RunsEveryLineOverEachLengthUpToTheLongest_WithZerosForUnusedLengths()
    {
        // Arrange — lengths 1, 3 and 19 for one side, 6 for the other; 2, 4, 5 and 7–18 nobody used.
        var stats = PrivateDialog("я кот абвгдежзиклмнопрсту", "привет");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());
        Drive(tab, stats);
        var lengths = Enumerable.Range(1, 19).Select(length => length.ToString(CultureInfo.InvariantCulture));

        // Act
        var series = GetMember<IReadOnlyList<ChartSeries>>(tab, "LengthDistributionSeries");

        // Assert
        series.Should().HaveCount(3);
        series.Should().OnlyContain(line => line.Points.Select(point => point.X).SequenceEqual(lengths));
        series.Should().OnlyContain(line => line.Points[1].Y == 0 && line.Points[17].Y == 0);
        series.Single(line => line.UserId == "2").Points.Single(point => point.Y > 0).X.Should().Be("6");
    }

    [Fact]
    public void Group_LengthDistribution_OpensInPercent()
    {
        // Arrange
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, Analyses.Group(30, serviceMessages: true));

        // Assert
        GetMember<DistributionScaleMode>(tab, "LengthDistributionScale").Should().Be(DistributionScaleMode.Percent);
        GetMember<ApexChartOptions<ChartPoint>>(tab, "LengthDistributionOptions").Should().BeSameAs(
            typeof(WordComparisonTabComponent).GetField("WordsDistributionByPercentOptions", MemberFlags)!.GetValue(tab));
    }

    [Fact]
    public void Private_LengthDistribution_OpensInCount()
    {
        // Arrange
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, PrivateDialog("завтра будет", "привет"));

        // Assert
        GetMember<DistributionScaleMode>(tab, "LengthDistributionScale").Should().Be(DistributionScaleMode.Absolute);
        GetMember<ApexChartOptions<ChartPoint>>(tab, "LengthDistributionOptions").Should().BeSameAs(
            typeof(WordComparisonTabComponent).GetField("WordsDistributionByCountOptions", MemberFlags)!.GetValue(tab));
    }

    [Fact]
    public void PairOfGroupMembers_LengthDistribution_OpensInPercent_AsItsGroupDoes()
    {
        // Arrange
        var tab = TestCircuit.Inject(new WordComparisonTabComponent { IsPairOfGroupMembers = true });

        // Act
        Drive(tab, PrivateDialog("завтра будет", "привет"));

        // Assert
        GetMember<DistributionScaleMode>(tab, "LengthDistributionScale").Should().Be(DistributionScaleMode.Percent);
    }

    [Fact]
    public void LengthDistributionScale_KeepsEachKindsChoice_AcrossDialogSwitches()
    {
        // Arrange
        var group = Analyses.Group(30, serviceMessages: true);
        var privateChat = PrivateDialog("завтра будет", "привет");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());
        Drive(tab, group);
        SetMember(tab, "LengthDistributionScale", DistributionScaleMode.Absolute);

        // Act
        Drive(tab, privateChat);
        var privateScale = GetMember<DistributionScaleMode>(tab, "LengthDistributionScale");
        SetMember(tab, "LengthDistributionScale", DistributionScaleMode.Percent);
        Drive(tab, group);
        var groupScale = GetMember<DistributionScaleMode>(tab, "LengthDistributionScale");
        Drive(tab, privateChat);

        // Assert
        privateScale.Should().Be(DistributionScaleMode.Absolute);
        groupScale.Should().Be(DistributionScaleMode.Absolute);
        GetMember<DistributionScaleMode>(tab, "LengthDistributionScale").Should().Be(DistributionScaleMode.Percent);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void EmojiComparison_ShowsOnlyWhenItsBusiestEmojiHasThreeUses(int uses, bool shown)
    {
        // Arrange
        var texts = Enumerable.Range(0, 10).Select(i => i < uses ? "завтра 😂" : "завтра");
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, PrivateDialog(texts));

        // Assert
        GetMember<IReadOnlyList<UserComparisonChartItem>>(tab, "EmojiComparisonChartItems").Should().HaveCount(shown ? 2 : 0);
    }

    [Fact]
    public async Task UserComparison_WithWordsToCompare_ShowsTheHeadingAndItsBlocks()
    {
        // Act
        var markup = await RenderAsync(PrivateDialog("завтра завтра привет", "привет погода"));

        // Assert
        markup.Should().Contain(ComparisonHeading)
            .And.Contain($"Top {StatisticsDisplayConstants.Words.TopComparisonCount} words")
            .And.Contain("Exclusive words");
    }

    [Fact]
    public async Task UserComparison_InAChatWithoutText_LeavesOutTheHeadingWithTheSection()
    {
        // Act
        var markup = await RenderAsync(AttachmentsOnly());

        // Assert
        markup.Should().Contain("Word length distribution").And.NotContain(ComparisonHeading);
    }

    [Fact]
    public async Task UserComparison_InAPeriodWithoutText_LeavesOutTheHeadingWithTheSection()
    {
        // Arrange
        var period = new ShownPeriod(AnalysisPeriod.OfYear(2024), new DateOnly(2026, 12, 15));

        // Act
        var markup = await RenderAsync(AttachmentsOnly(), Cascade.Of(CascadeNames.ShownPeriod, period));

        // Assert
        markup.Should().Contain($"No text messages {period.InPeriod}.").And.NotContain(ComparisonHeading);
    }

    [Fact]
    public async Task UserComparison_WithTextButNoLongWordEmojiOrExclusiveWord_LeavesOutTheHeadingWithTheSection()
    {
        // Act
        var markup = await RenderAsync(PrivateDialog("ок да", "ну та"));

        // Assert
        markup.Should().NotContain("No text messages").And.NotContain(ComparisonHeading);
    }

    [Theory]
    [InlineData(1, 12)]
    [InlineData(2, 12)]
    [InlineData(3, 8)]
    [InlineData(5, 6)]
    public void Group_Catchphrases_GiveABlockOnlyToAMemberWithAPhrase_AndShareTheRowByTheirNumber(int withPhrase, int span)
    {
        // Arrange
        var tab = TestCircuit.Inject(new WordComparisonTabComponent());

        // Act
        Drive(tab, GroupWhere(withPhrase, members: 6));

        // Assert
        Count(tab, "SignatureColumns").Should().Be(6);
        Count(tab, "CatchphraseColumns").Should().Be(withPhrase);
        Count(tab, "MembersWithoutCatchphrases").Should().Be(6 - withPhrase);
        GetMember<int>(tab, "CatchphraseColumnSpan").Should().Be(span);
        GetMember<int>(tab, "SignatureColumnSpan").Should().Be(6);
    }

    [Fact]
    public async Task Group_Catchphrases_NameTheMembersWithoutOneInALineUnderTheBlocks()
    {
        // Act
        var card = CatchphrasesCardOf(await RenderAsync(GroupWhere(withPhrase: 1, members: 3)));

        // Assert
        card.Should().Contain("see you tomorrow then").And.Contain("No message repeated word for word: Member 2, Member 3.");
    }

    [Fact]
    public async Task Group_Catchphrases_AreOneSentence_WhenNobodyHasAPhrase()
    {
        // Act
        var card = CatchphrasesCardOf(await RenderAsync(GroupWhere(withPhrase: 0, members: 3)));

        // Assert
        card.Should().Contain("No message repeated word for word.").And.NotContain("Member");
    }

    [Fact]
    public async Task Private_Catchphrases_KeepABlockForEachSide()
    {
        // Arrange
        var texts = Enumerable.Range(0, 20).Select(i => i % 2 == 0 ? "see you tomorrow then" : $"answer number {i}");

        // Act
        var card = CatchphrasesCardOf(await RenderAsync(PrivateDialog(texts)));

        // Assert
        card.Should().Contain("see you tomorrow then").And.Contain("No message repeated word for word.");
    }

    private static DialogAnalysisResult GroupWhere(int withPhrase, int members)
    {
        var users = Enumerable.Range(1, members).Select(i => new User { Id = $"u{i}", FirstName = $"Member {i}" }).ToList();
        var messages = Enumerable.Range(0, members * 10)
            .Select(i => (Author: i % members + 1, Index: i))
            .Select(item => new Message
            {
                FromId = $"u{item.Author}",
                Text = item.Author <= withPhrase ? "see you tomorrow then" : $"thought number {item.Index} of mine",
                MessageId = item.Index.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc).AddHours(item.Index * 5),
            })
            .ToList();
        return new DialogAnalysisResult("d", "Weekend hike", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    /// <summary>The text of the card, its tags left out.</summary>
    private static string CatchphrasesCardOf(string markup)
    {
        var card = markup[markup.IndexOf("Catchphrases", StringComparison.Ordinal)..];
        return WebUtility.HtmlDecode(Regex.Replace(card, "<[^>]+>", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)));
    }

    private static int Count(WordComparisonTabComponent tab, string name) => GetMember<ICollection>(tab, name).Count;

    private const string ComparisonHeading = "Comparison between";

    private static async Task<string> RenderAsync(DialogAnalysisResult stats, params Cascade[] cascades)
    {
        await using var host = new TabRenderHost(new ScopedAppState());
        return await host.RenderAsync(
            typeof(WordComparisonTab), new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = stats }, cascades);
    }

    private static DialogAnalysisResult AttachmentsOnly()
    {
        var messages = Enumerable.Range(0, 10)
            .Select(i => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2024, 4, 2, 9, 0, 0, DateTimeKind.Utc).AddHours(i * 7),
                Media = new Media { Type = MediaType.Photo },
            })
            .ToList();
        return Analyses.PrivateChat("d", "d", messages, MessagesBuilder.Authors());
    }

    private static DialogAnalysisResult PrivateDialog(string firstUserText, string secondUserText) =>
        PrivateDialog(Enumerable.Range(0, 10).Select(i => i % 2 == 0 ? firstUserText : secondUserText));

    private static DialogAnalysisResult PrivateDialog(IEnumerable<string> texts)
    {
        var messages = texts
            .Select((text, i) => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                Text = text,
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2021, 1, 1).AddDays(i),
            })
            .ToList();
        return Analyses.PrivateChat("d", "d", messages, MessagesBuilder.Authors());
    }

    private static IEnumerable<string> ExclusiveWords(WordComparisonTabComponent tab) =>
        GetMember<IReadOnlyList<ExclusiveWordsRow>>(tab, "ExclusiveWordsRows")
            .SelectMany(row => row.WordsByUser.Values)
            .Select(word => word.Word);

    private static IEnumerable<string> ComparedWords(WordComparisonTabComponent tab) =>
        GetMember<IReadOnlyList<UserComparisonChartItem>>(tab, "WordComparisonChartItems")
            .Select(item => item.Category)
            .Distinct();

    private static T GetMember<T>(WordComparisonTabComponent tab, string name) =>
        (T)typeof(WordComparisonTabComponent).GetProperty(name, MemberFlags)!.GetValue(tab)!;

    private static void SetMember(WordComparisonTabComponent tab, string name, object value) =>
        typeof(WordComparisonTabComponent).GetProperty(name, MemberFlags)!.SetValue(tab, value);

    private static void Drive(StatisticsTabBase tab, DialogAnalysisResult stats)
    {
        typeof(StatisticsTabBase).GetProperty(nameof(StatisticsTabBase.Statistics))!.SetValue(tab, stats);
        typeof(ComponentBase).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tab, null);
    }
}

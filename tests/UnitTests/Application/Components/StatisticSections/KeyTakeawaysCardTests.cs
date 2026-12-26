using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.StatisticSections;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.StatisticSections;

public class KeyTakeawaysCardTests
{
    private static readonly ShareLead Lead = new("a", "b", 60, DifferenceDegree.Marked);

    private static readonly Takeaway[] EveryKind =
    [
        new VolumeTakeaway(Lead, MessageLength: null),
        new ConversationTakeaway(Lead, Lead, PausesCount: 20),
        new RhythmTakeaway(
            DayOfWeek.Monday, 23, 40, 60, new TimePeriod(new DateTime(2025, 4, 1), new DateTime(2025, 4, 9)), new DateOnly(2025, 6, 1)),
        new YearChangeTakeaway(2025, 200, 2024, 100, IsLatestYear: false, DifferenceDegree.Marked),
    ];

    private static readonly Takeaway[] EveryGroupKind =
    [
        new GroupVolumeTakeaway("a", 30, 2, 5, SilentMembersCount: 1),
        new GroupResponseTakeaway("a", ReceivedReactions: 10, ReceivedReplies: 5),
        new GroupRhythmTakeaway(
            DayOfWeek.Monday, 23, new LiveliestDay(new DateOnly(2025, 3, 1), 4), LongestSilence: null, new DateOnly(2025, 6, 1)),
        new YearChangeTakeaway(2025, 200, 2024, 100, IsLatestYear: false, DifferenceDegree.Marked, new YearAuthors(4, 5)),
    ];

    [Fact]
    public void PrivateOverview_WordsEveryTakeaway_NamingParticipantsTheColorMapKnows()
    {
        // Arrange
        var statistics = Analyses.Private();
        var tab = new TestTab(statistics);

        // Act
        var takeaways = tab.GetTakeaways();

        // Assert
        takeaways.Select(sentence => sentence.Takeaway).Should().Equal(new KeyTakeaways(statistics).Items);
        takeaways.Should().NotBeEmpty("the fixture is past the takeaway floors");

        var members = takeaways
            .SelectMany(sentence => sentence.Fragments)
            .Where(fragment => fragment.Kind == SentenceFragmentKind.Subject)
            .ToList();
        members.Should().NotBeEmpty();
        members.Select(fragment => fragment.Text).Should().BeSubsetOf(["Alice Anderson", "Bob Brown"]);
        members.Should().OnlyContain(fragment => fragment.SubjectKey != null && tab.GetColorMap().ContainsKey(fragment.SubjectKey));
    }

    [Fact]
    public void GroupOverview_WordsEveryTakeaway_NamingMembersAsThePageDoes()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(userCount: 6, includeServiceMessages: false);
        var statistics = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
        var tab = new TestTab(statistics);

        // Act
        var takeaways = tab.GetTakeaways();

        // Assert
        takeaways.Select(sentence => sentence.Takeaway).Should().Equal(new KeyTakeaways(statistics).Items);
        takeaways.Select(sentence => sentence.Takeaway).Should().ContainItemsAssignableTo<GroupVolumeTakeaway>(
            "the fixture is past the takeaway floors and has more than two authors");

        var namesById = users.ToDictionary(user => user.Id, user => user.FullName);
        takeaways
            .SelectMany(sentence => sentence.Fragments)
            .Where(fragment => fragment.Kind == SentenceFragmentKind.Subject)
            .Should().NotBeEmpty()
            .And.OnlyContain(fragment => fragment.SubjectKey != null && namesById[fragment.SubjectKey] == fragment.Text);
    }

    [Fact]
    public void YearChangeIcon_FollowsTheDirectionOfTheChange()
    {
        // Arrange
        var busier = new YearChangeTakeaway(2025, 200, 2024, 100, IsLatestYear: false, DifferenceDegree.Marked);
        var quieter = new YearChangeTakeaway(2025, 100, 2024, 200, IsLatestYear: false, DifferenceDegree.Marked);
        var level = new YearChangeTakeaway(2025, 100, 2024, 105, IsLatestYear: false, DifferenceDegree.Negligible);

        // Act & Assert
        KeyTakeawaysCardComponent.IconOf(busier).Should().Be(Fas.ArrowTrendUp);
        KeyTakeawaysCardComponent.IconOf(quieter).Should().Be(Fas.ArrowTrendDown);
        KeyTakeawaysCardComponent.IconOf(level).Should().NotBe(Fas.ArrowTrendUp).And.NotBe(Fas.ArrowTrendDown);
    }

    [Fact]
    public void EveryTakeawayKind_HasAnIcon()
    {
        // Act
        var icons = EveryKind.Select(KeyTakeawaysCardComponent.IconOf).ToList();
        var groupIcons = EveryGroupKind.Select(KeyTakeawaysCardComponent.IconOf).ToList();

        // Assert
        icons.Should().OnlyHaveUniqueItems();
        groupIcons.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void GroupRhythm_SharesThePrivateRhythmIcon()
    {
        // Act & Assert
        KeyTakeawaysCardComponent.IconOf(EveryGroupKind[2]).Should().Be(KeyTakeawaysCardComponent.IconOf(EveryKind[2]));
    }

    [Fact]
    public void EveryTakeawayKind_PointsAtTheTabHoldingItsEvidence()
    {
        // Arrange
        var links = new StatTabLinks("p", DialogStatTabs.All, AnalysisPeriod.AllTime);

        // Act
        var evidence = EveryKind
            .Select(KeyTakeawaysCardComponent.EvidenceTabOf)
            .Select(target => links.To(target.TabKey, target.SubTabKey))
            .ToList();

        // Assert
        evidence.Should().Equal(
            new StatTabLink("Conversations", "Balance", "/dialogs/p/statistics?tab=conversations&sub=balance"),
            new StatTabLink("Conversations", "Killers & revivers", "/dialogs/p/statistics?tab=conversations&sub=killerReviverStats"),
            new StatTabLink("Time", "Date statistics", "/dialogs/p/statistics?tab=time&sub=dateStats"),
            new StatTabLink("Trends", "Year over year", "/dialogs/p/statistics?tab=overTime&sub=yearOverYear"));
    }

    [Fact]
    public void EveryGroupTakeawayKind_PointsAtTheTabHoldingItsEvidence()
    {
        // Arrange
        var links = new StatTabLinks("g", DialogStatTabs.All, AnalysisPeriod.AllTime);

        // Act
        var evidence = EveryGroupKind
            .Select(KeyTakeawaysCardComponent.EvidenceTabOf)
            .Select(target => links.To(target.TabKey, target.SubTabKey))
            .ToList();

        // Assert
        evidence.Should().Equal(
            new StatTabLink("Conversations", "Balance", "/dialogs/g/statistics?tab=conversations&sub=balance"),
            new StatTabLink("Influence", "Ranking", "/dialogs/g/statistics?tab=influence&sub=influenceRanking"),
            new StatTabLink("Time", "Date statistics", "/dialogs/g/statistics?tab=time&sub=dateStats"),
            new StatTabLink("Trends", "Year over year", "/dialogs/g/statistics?tab=overTime&sub=yearOverYear"));
    }

    [Fact]
    public void InTheSimpleView_ATakeawayNamesATabOfTheRowAsTheRowDoes_AndAnyOtherAsTheTreeDoes()
    {
        // Arrange
        var links = new StatTabLinks("p", DialogStatTabs.All, AnalysisPeriod.AllTime, new StatTabRow(DialogStatTabs.All, DialogStatTabs.SimpleView));

        // Act
        var evidence = EveryKind
            .Select(KeyTakeawaysCardComponent.EvidenceTabOf)
            .Select(target => links.To(target.TabKey, target.SubTabKey))
            .ToList();

        // Assert
        evidence.Select(link => link?.Name).Should().Equal("Balance", "Killers & revivers", "Time", "Year over year");
        evidence[2].Should().Be(new StatTabLink("Time", null, "/dialogs/p/statistics?tab=time&sub=dateStats"));
    }

    private sealed class TestTab : CountStatisticsTabComponent
    {
        public TestTab(DialogAnalysisResult statistics) => Statistics = statistics;

        public IReadOnlyList<TakeawaySentence> GetTakeaways() => Takeaways;
        public IReadOnlyDictionary<string, string> GetColorMap() => GetUserColorMap();
    }
}

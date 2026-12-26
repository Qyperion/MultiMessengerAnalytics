using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class ReactionInsightsTabTests
{
    private const int GroupTopK = GroupPresentationContext.DefaultTopK;

    [Fact]
    public void ReactionMatrixRowTotal_IsEveryReactionTheMemberGave_ToTheOmittedMembersToo()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true, reactors: true);

        // Act
        var matrix = BuildTab(stats).Matrix;

        // Assert
        var given = stats.InteractionNetwork.ReactionsGivenByUserId;
        matrix.Rows.Should().OnlyContain(row => row.RowTotal == NumberFormat.Integer(given.GetValueOrDefault(row.MemberId)));
        matrix.Rows.Should().Contain(row => row.Cells.Sum(cell => cell.Value) < given.GetValueOrDefault(row.MemberId),
            "some reactions go to members the matrix leaves out");
    }

    [Fact]
    public void WithReactorData_RendersCoverageAndAllSections()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(14, mentions: true, reactors: true));

        // Assert
        tab.HasData.Should().BeTrue();
        tab.Attributed.Should().BeGreaterThan(0);
        tab.Total.Should().BeGreaterThan(tab.Attributed, "the fixture leaves some reactors undisclosed");
        tab.IsPartial.Should().BeTrue();
        tab.Share.Should().BeInRange(0, 1);

        tab.Matrix.HasRows.Should().BeTrue();
        tab.Matrix.ColumnNames.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        tab.Matrix.Rows.Should().OnlyContain(row => row.RowTotal != null);

        tab.MemberOptions.Should().NotBeEmpty();
        tab.TopFans.Should().NotBeEmpty("the default member is the most-fanned one");
        tab.TopFans.Select(fan => fan.Count).Should().BeInDescendingOrder();

        tab.Pairs.Should().HaveCountLessThanOrEqualTo(15);
        tab.Pairs.Select(pair => pair.Total).Should().BeInDescendingOrder();
        tab.Pairs.Should().OnlyContain(pair => pair.IsMutual == (pair.Reciprocity >= 0.5));

        tab.Givers.HasRows.Should().BeTrue();
        tab.Givers.ColumnTitles.Should().Equal("Given", "Received (attributed)", "Given ÷ received", "Most given");
        tab.Givers.NamedRows.Select(row => row.BarValue).Should().BeInDescendingOrder();
    }

    [Fact]
    public void WithReactorData_DrawsTheReactionNetworkOverNamedAndWeightedMembers()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(14, mentions: true, reactors: true));

        // Assert
        tab.Edges.Should().NotBeEmpty();
        tab.Edges.Sum(edge => edge.Count).Should().Be(tab.Attributed);
        var endpoints = tab.Edges.SelectMany(edge => new[] { edge.FromUserId, edge.ToUserId }).Distinct().ToList();
        tab.Names.Keys.Should().Contain(endpoints);
        tab.Weights.Keys.Should().Contain(endpoints);
    }

    [Fact]
    public void ReactionNetworkReadings_SayOnlyKnownReactorsAreDrawn()
    {
        // Act
        string chord = TestTab.ChordReading(leavesMembersOut: true);

        // Assert
        chord.Should().Contain("Only reactions with a known reactor are drawn.").And.Contain("among the members shown");
        TestTab.GraphReading.Should().Contain("Only reactions with a known reactor are drawn.");
        TestTab.CountText(1).Should().Be("1 reaction");
        TestTab.CountText(2).Should().Be("2 reactions");
    }

    [Fact]
    public void CoverageMath_ReconstructsTheReactionTotal()
    {
        // Arrange & Act
        var stats = Analyses.Group(14, mentions: true, reactors: true);
        var tab = BuildTab(stats);

        // Assert
        tab.Attributed.Should().Be(stats.InteractionNetwork.AttributedReactions);
        tab.Total.Should().Be(stats.Influence.TotalReceivedReactions);
        (stats.InteractionNetwork.AttributedReactions + stats.InteractionNetwork.UnattributedReactions)
            .Should().Be(tab.Total);
    }

    [Fact]
    public void SwitchingMember_ReDerivesTheFanList()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(14, mentions: true, reactors: true));
        var defaultFans = tab.TopFans;
        var otherMember = tab.MemberOptions[1].Id;

        // Act
        tab.SelectedId = otherMember;

        // Assert
        tab.TopFans.Should().OnlyContain(fan => fan.UserId != otherMember);
        tab.TopFans.Should().NotBeEquivalentTo(defaultFans);
    }

    [Fact]
    public void ThePickedMember_IsKeptForTheNextPeriod_AndComesBackAfterOneWithoutThem()
    {
        // Arrange
        var page = new CardViews();
        var stats = Analyses.Group(14, mentions: true, reactors: true);
        var before = new TestTab(stats, views: page);
        var mostReacted = before.SelectedId;
        var picked = before.MemberOptions[2].Id;

        // Act
        before.SelectedId = picked;
        var without = new TestTab(BuildFullyAttributedGroup(reactorsPerMessage: 2), views: page);
        var after = new TestTab(stats, views: page);

        // Assert
        picked.Should().NotBe(mostReacted);
        without.SelectedId.Should().Be("a", "nobody reacted to the picked member there");
        after.SelectedId.Should().Be(picked);
    }

    [Fact]
    public void PartialCoverage_NamesEveryReasonAReactionStaysUnattributed()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { UnattributedReactions = "the source hides some reactors" };

        // Act
        var tab = new TestTab(Analyses.Group(14, mentions: true, reactors: true), appState);

        // Assert
        tab.Coverage.Should().StartWith($"{tab.Attributed} of {tab.Total} reactions are attributed to a member (")
            .And.Contain("The rest stay unattributed: the source hides some reactors, and a reaction from someone")
            .And.Contain("someone who posted nothing in the loaded history")
            .And.Contain("to one's own message");
    }

    [Fact]
    public void PartialCoverage_OfASourceNamingEveryReactor_GivesOnlyTheReasonsOfTheAnalysis()
    {
        // Arrange & Act
        var tab = new TestTab(Analyses.Group(14, mentions: true, reactors: true), new ScopedAppState { Services = { DataProvider = new FakeDataProvider() } });

        // Assert
        tab.Coverage.Should().Contain("The rest stay unattributed: a reaction from someone who posted nothing");
    }

    [Fact]
    public void FullCoverage_SaysEveryReactionIsAttributed()
    {
        // Arrange & Act
        var tab = BuildTab(BuildFullyAttributedGroup(reactorsPerMessage: 2));

        // Assert
        tab.IsPartial.Should().BeFalse();
        tab.Coverage.Should().Be("All 4 reactions are attributed to a member.");
    }

    [Fact]
    public void FullCoverage_OfASingleReaction_NamesIt_AndFillsEverySection()
    {
        // Arrange & Act
        var tab = BuildTab(BuildFullyAttributedGroup(reactorsPerMessage: 1, messageCount: 1));

        // Assert
        tab.Coverage.Should().Be("The only reaction is attributed to a member.");
        tab.SelectedId.Should().Be("a");
        tab.TopFans.Should().ContainSingle().Which.UserId.Should().Be("b");
        tab.Pairs.Should().ContainSingle().Which.Total.Should().Be(1);
        tab.Givers.NamedRows.Should().ContainSingle().Which.UserId.Should().Be("b");
    }

    [Fact]
    public void WithoutReactorData_HasNoData_AndEmptyProjections()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.HasData.Should().BeFalse();
        tab.Attributed.Should().Be(0);
        tab.Matrix.HasRows.Should().BeFalse();
        tab.MemberOptions.Should().BeEmpty();
        tab.SelectedId.Should().BeNullOrEmpty();
        tab.TopFans.Should().BeEmpty();
        tab.Pairs.Should().BeEmpty();
        tab.Givers.HasRows.Should().BeFalse();
    }

    [Fact]
    public void DegenerateGroup_HasNothingToShow()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.DegenerateGroup());

        // Assert
        tab.HasData.Should().BeFalse();
        tab.Matrix.HasRows.Should().BeFalse();
        tab.MemberOptions.Should().BeEmpty();
        tab.Pairs.Should().BeEmpty();
    }

    [Fact]
    public void Givers_DivideGivenByReceivedAndNameTheMostGivenReactions()
    {
        // Arrange
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        var users = new[] { "a", "b", "c" }.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();
        List<Message> messages =
        [
            TestMessages.Text("1", "a", start, reactions: [new Reaction { Emoji = "👍", Count = 2, ReactorUserIds = ["b", "c"] }]),
            TestMessages.Text("2", "b", start.AddMinutes(1), reactions: [new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["a"] }]),
            TestMessages.Text("3", "c", start.AddMinutes(2)),
        ];

        // Act
        var tab = BuildTab(new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        var rows = tab.Givers.NamedRows.ToDictionary(row => row.UserId!);
        rows["a"].Cells[2].Should().Be(NumberFormat.Times(0.5));
        rows["b"].Cells[2].Should().Be(NumberFormat.Times(1));
        rows["a"].Cells[3].Should().Be("🔥 1");
        rows["b"].Cells[3].Should().Be("👍 1");
    }

    [Fact]
    public void Givers_LeaveAReactionOnOnesOwnMessageOutOfBothGivenAndMostGiven()
    {
        // Arrange
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        var users = new[] { "a", "b" }.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();
        List<Message> messages =
        [
            TestMessages.Text("1", "a", start, reactions: [new Reaction { Emoji = "❤", Count = 2, ReactorUserIds = ["a", "b"] }]),
            TestMessages.Text("2", "b", start.AddMinutes(1), reactions: [new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["a"] }]),
        ];

        // Act
        var tab = BuildTab(new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        var a = tab.Givers.NamedRows.Single(row => row.UserId == "a");
        a.Cells[0].Should().Be(NumberFormat.Integer(1));
        a.Cells[3].Should().Be("🔥 1");
    }

    [Fact]
    public void Givers_AMemberNoOneReactedToHasNoRatio()
    {
        // Arrange & Act
        var tab = BuildTab(BuildFullyAttributedGroup(reactorsPerMessage: 2));

        // Assert
        var row = tab.Givers.NamedRows.Single(row => row.UserId == "b");
        row.Cells[2].Should().Be(Placeholder.Missing);
        row.SortValueAt(2).Should().BeNull();
    }

    private static TestTab BuildTab(DialogAnalysisResult stats) => new(stats);

    private static DialogAnalysisResult BuildFullyAttributedGroup(int reactorsPerMessage, int messageCount = 2)
    {
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        var users = new[] { "a", "b", "c" }.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();
        var reactors = new[] { "b", "c" }.Take(reactorsPerMessage).ToList();
        var reacted = Enumerable.Range(1, messageCount)
            .Select(index => TestMessages.Text(index.ToString(CultureInfo.InvariantCulture), "a", start.AddMinutes(index),
                reactions: [new Reaction { Emoji = "👍", Count = reactors.Count, ReactorUserIds = reactors }]));
        var plain = new[] { "b", "c" }.Select((id, index) => TestMessages.Text(id, id, start.AddHours(1 + index), reactions: []));
        var messages = reacted.Concat(plain).ToList();
        return new DialogAnalysisResult("f", "Full", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private sealed class TestTab : ReactionInsightsTabComponent
    {
        public TestTab(DialogAnalysisResult stats, ScopedAppState? appState = null, CardViews? views = null)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            PageCardViews = views;
            if (appState is not null)
                AppState = appState;

            OnParametersSet();
        }

        public string? SelectedId
        {
            get => SelectedMemberId;
            set => SelectedMemberId = value;
        }

        public bool HasData => HasReactorData;
        public IReadOnlyList<InteractionEdge> Edges => ReactionEdges;
        public IReadOnlyDictionary<string, string> Names => MemberNamesById;
        public IReadOnlyDictionary<string, int> Weights => MessagesCountByMemberId;
        public static string ChordReading(bool leavesMembersOut) => ReactionChordReading(leavesMembersOut);
        public static string GraphReading => ReactionNetworkReading;
        public static string CountText(int count) => ReactionsText(count);
        public bool IsPartial => IsPartialCoverage;
        public int Attributed => AttributedReactions;
        public int Total => TotalReactions;
        public double Share => AttributedShare;
        public string Coverage => CoverageMessage;
        public MemberMatrixModel Matrix => ReactionMatrix;
        public new IReadOnlyList<MemberOption> MemberOptions => base.MemberOptions;
        public new IReadOnlyList<FanRow> TopFans => base.TopFans;
        public IReadOnlyList<ReciprocityPairRow> Pairs => ReactionPairs;
        public GroupBreakdown Givers => GiversBreakdown;
    }
}

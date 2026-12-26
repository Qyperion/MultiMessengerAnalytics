using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class CountStatisticsTabGroupTests
{
    [Fact]
    public void IsGroup_ReflectsDialogKind()
    {
        // Act & Assert
        BuildTab(Analyses.Group(6, serviceMessages: true)).GetIsGroup().Should().BeTrue();
        BuildTab(Analyses.Private()).GetIsGroup().Should().BeFalse();
    }

    [Fact]
    public void Leaderboard_RanksMembersByMessageCountDescending_WithSequentialRanks()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(6));

        // Act
        var rows = tab.GetLeaderboard();

        // Assert
        rows.Should().NotBeEmpty();
        rows.Select(r => r.Rank).Should().Equal(Enumerable.Range(1, rows.Count));
        rows.Select(r => r.Messages).Should().BeInDescendingOrder();
        rows.Should().OnlyContain(r => !string.IsNullOrWhiteSpace(r.Name));
    }

    [Fact]
    public void Leaderboard_SharesSumToOne_WhenEveryMessageIsAttributable()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(6));

        // Assert
        tab.GetLeaderboard().Sum(r => r.Share).Should().BeApproximately(1.0, 1e-9);
        tab.GetLeaderboard().Should().OnlyContain(r => r.Share > 0 && r.Share <= 1);
    }

    [Fact]
    public void TopContributors_CappedAtTen_OfTheFullLeaderboard()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(14));

        // Assert
        tab.GetLeaderboard().Should().HaveCount(14);
        tab.GetTopContributors().Should().HaveCount(10);
    }

    [Fact]
    public void TopContributors_AreTheWholeLeaderboard_WhenTheRosterFitsWithinTopN()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(5));

        // Assert
        tab.GetTopContributors().Should().HaveCount(tab.GetLeaderboard().Count);
    }

    [Fact]
    public void TopContributors_PastTheColorBudget_ShadeTheBarsOfTheMembersTheLegendFolds()
    {
        // Arrange
        const int topK = UserColorsPalette.TopColorCount + 3;
        var tab = new TestTab(Analyses.Group(topK + 2), TopKState(topK));

        // Act
        var colors = tab.GetTopContributors().Select(tab.GetTopContributorColor).ToList();

        // Assert
        colors.Should().HaveCount(topK);
        colors.Take(UserColorsPalette.TopColorCount).Should().Equal(UserColorsPalette.Series.Take(UserColorsPalette.TopColorCount));
        colors.Skip(UserColorsPalette.TopColorCount).Should().Equal(UserColorsPalette.OutsideLegend.Take(3));
    }

    [Fact]
    public void TopContributors_LeadWithRankOne_SoTheChartReadsLikeTheLeaderboardUnderIt()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(12));

        // Assert
        var topContributors = tab.GetTopContributors();
        topContributors.Should().Equal(tab.GetLeaderboard().Take(topContributors.Count));
        topContributors.Select(row => row.Rank).Should().BeInAscendingOrder();
    }

    [Fact]
    public void Owner_ReportsShareRankRepliesAndMedianResponse()
    {
        // Arrange
        var tab = BuildTab(BuildOwnerGroup(ownerRounds: 12), OwnerId);

        // Act
        var owner = tab.GetOwner();

        // Assert
        owner.Should().NotBeNull();
        owner!.Messages.Should().Be(12);
        owner.Share.Should().BeApproximately(12.0 / 32, 1e-9);
        owner.Rank.Should().Be(2);
        owner.RankedMembersCount.Should().Be(3);
        owner.RankText.Should().Be("2 of 3");
        owner.RepliesSent.Should().Be(4);
        owner.RepliesReceived.Should().Be(3);
        owner.MedianResponse.Should().Be(TimeSpan.FromSeconds(30));
        owner.TurnsCount.Should().Be(12);
    }

    [Fact]
    public void Owner_ShowsFromTheMinimumMessageCount()
    {
        // Arrange
        var atMinimum = BuildTab(BuildOwnerGroup(ownerRounds: OwnerInGroup.MinMessages), OwnerId);
        var belowMinimum = BuildTab(BuildOwnerGroup(ownerRounds: OwnerInGroup.MinMessages - 1), OwnerId);

        // Act & Assert
        atMinimum.GetOwner().Should().NotBeNull();
        belowMinimum.GetOwner().Should().BeNull();
    }

    [Fact]
    public void Owner_IsNull_WhenTheOwnerNeverWroteOrIsUnknown()
    {
        // Arrange
        var stats = BuildOwnerGroup(ownerRounds: 12);

        // Act & Assert
        BuildTab(stats, "silent").GetOwner().Should().BeNull();
        BuildTab(stats, ownerId: null).GetOwner().Should().BeNull();
    }

    [Fact]
    public void Owner_WithTooFewTurns_ShowsNoMedianResponse()
    {
        // Arrange
        var start = new DateTime(2023, 3, 1, 10, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message> { TextMessage("a-1", "a", start) };
        messages.AddRange(Enumerable.Range(1, 12).Select(i => TextMessage($"me-{i}", OwnerId, start.AddSeconds(i * 20))));
        var stats = new DialogAnalysisResult(
            "o", "Owner", messages, OwnerGroupUsers, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var owner = BuildTab(stats, OwnerId).GetOwner()!;

        // Assert
        owner.MedianResponse.Should().BeNull();
        owner.MedianResponseText.Should().Be("—");
        owner.TurnsCaption.Should().Be("over 1 turn");
    }

    [Fact]
    public void Owner_InAPeriod_CountsOnlyThePeriodsMessages()
    {
        // Arrange
        var earlier = new DateTime(2022, 6, 1, 10, 0, 0, DateTimeKind.Utc);
        var messages = BuildOwnerMessages(ownerRounds: 12).ToList();
        messages.Add(TextMessage("a-2022", "a", earlier));
        messages.AddRange(Enumerable.Range(1, 5).Select(i => TextMessage($"me-2022-{i}", OwnerId, earlier.AddMinutes(i))));
        var history = new DialogAnalysisResult(
            "o", "Owner", messages, OwnerGroupUsers, new StatisticsConfiguration(), DialogKind.Group);
        var today = new DateOnly(2026, 10, 26);

        // Act
        var allTime = BuildTab(history, OwnerId).GetOwner()!;
        var in2023 = BuildTab(SliceOfYear(history, 2023, today), OwnerId).GetOwner()!;
        var in2022 = BuildTab(SliceOfYear(history, 2022, today), OwnerId).GetOwner();

        // Assert
        allTime.Messages.Should().Be(17);
        in2023.Messages.Should().Be(12);
        in2023.Share.Should().BeApproximately(12.0 / 32, 1e-9);
        in2023.RankText.Should().Be("2 of 3");
        in2022.Should().BeNull();
    }

    private const string OwnerId = "me";

    private static readonly List<User> OwnerGroupUsers =
    [
        new() { Id = "a", FirstName = "Anna" },
        new() { Id = OwnerId, FirstName = "Me" },
        new() { Id = "b", FirstName = "Bob" },
        new() { Id = "silent", FirstName = "Silent" },
    ];

    private static DialogAnalysisResult BuildOwnerGroup(int ownerRounds) => new(
        "o", "Owner", BuildOwnerMessages(ownerRounds).ToList(), OwnerGroupUsers, new StatisticsConfiguration(), DialogKind.Group);

    // "a" posts five, then alternates with the owner, who answers 30 s later; "b" closes with three. The owner replies
    // in rounds 0–3, "a" in rounds 1–2 and "b" to the owner's last message: 4 replies sent, 3 received.
    private static IEnumerable<Message> BuildOwnerMessages(int ownerRounds)
    {
        var start = new DateTime(2023, 3, 1, 10, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < 5; i++)
            yield return TextMessage($"a-pre-{i}", "a", start.AddSeconds(i * 10));

        var roundStart = start.AddMinutes(1);
        for (int round = 0; round < ownerRounds; round++)
        {
            var at = roundStart.AddMinutes(round * 2);
            yield return TextMessage($"a-{round}", "a", at, replyTo: round is 1 or 2 ? $"me-{round - 1}" : null);
            yield return TextMessage($"me-{round}", OwnerId, at.AddSeconds(30), replyTo: round <= 3 ? $"a-{round}" : null);
        }

        var lastOwnerMessage = roundStart.AddMinutes((ownerRounds - 1) * 2).AddSeconds(30);
        yield return TextMessage("b-0", "b", lastOwnerMessage.AddSeconds(30), replyTo: $"me-{ownerRounds - 1}");
        yield return TextMessage("b-1", "b", lastOwnerMessage.AddSeconds(50));
        yield return TextMessage("b-2", "b", lastOwnerMessage.AddSeconds(70));
    }

    [Fact]
    public void VocabularyRichness_OfASideBelowOneWindowOfWords_ReadsADash_AndHasNoRatio()
    {
        // Arrange
        int window = StatisticsConstants.Vocabulary.RichnessWindowWords;
        var start = new DateTime(2025, 1, 1, 9, 0, 0);
        var users = new List<User> { new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" } };
        var messages = new List<Message>
        {
            TestMessages.Text("1", "a", start, string.Join(' ', Enumerable.Range(0, window).Select(index => $"w{index:D4}"))),
            TestMessages.Text("2", "b", start.AddMinutes(1), "see you soon"),
        };
        var tab = BuildTab(Analyses.PrivateChat("d", "Dialog", messages, users));

        // Act
        var richness = tab.Row("Vocabulary", "Vocabulary richness");

        // Assert
        richness.ValueFunc(tab.MemberStatistics("a")).Should().Be(NumberFormat.Decimal3(1));
        richness.ValueFunc(tab.MemberStatistics("b")).Should().Be(Placeholder.Missing);
        richness.Magnitude!(tab.MemberStatistics("b")).Should().BeNull();
    }

    [Theory]
    [InlineData("Length distribution", "Writing effort (0–1)")]
    [InlineData("Message length", "Mode")]
    [InlineData("Message length", "Median")]
    [InlineData("Message length", "Average")]
    [InlineData("Word length", "Mode")]
    [InlineData("Word length", "Median")]
    [InlineData("Word length", "Average")]
    public void Lengths_OfASideThatSentOnlyMedia_ReadADash_AndHaveNoRatio(string section, string name)
    {
        // Arrange
        var tab = BuildTab(TextAgainstMediaOnly());

        // Act
        var row = tab.Row(section, name);

        // Assert
        row.ValueFunc(tab.MemberStatistics("a")).Should().NotBe(Placeholder.Missing);
        row.ValueFunc(tab.MemberStatistics("b")).Should().Be(Placeholder.Missing);
        ParticipantRatio.Format(row, tab.MemberStatistics("a"), tab.MemberStatistics("b")).Should().Be(ParticipantRatio.NotComparable);
    }

    [Fact]
    public void AverageLengthCard_OfASideThatSentOnlyMedia_HasNoLength_AndNoComparison()
    {
        // Arrange
        var tab = BuildTab(TextAgainstMediaOnly());

        // Act
        var entries = tab.GetAverageMessageLengths();

        // Assert
        entries.Select(entry => entry.Length).Should().Equal(15, null);
        AverageLengthComparison.Note(entries).Should().BeNull();
    }

    [Fact]
    public void Leaderboard_OfAMemberWhoSentOnlyMedia_HasNoAverageLength()
    {
        // Arrange
        var start = new DateTime(2025, 1, 1, 9, 0, 0);
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" }, new() { Id = "c", FirstName = "Cid" },
        };
        var messages = new List<Message>
        {
            TestMessages.Text("1", "a", start, "hello there"),
            TestMessages.Text("2", "c", start.AddMinutes(1), "hi"),
            PhotoMessage("3", "b", start.AddMinutes(2)),
            PhotoMessage("4", "b", start.AddMinutes(3)),
        };
        var tab = BuildTab(new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Act
        var rows = tab.GetLeaderboard();

        // Assert
        rows.Single(row => row.UserId == "b").MeanMessageLength.Should().BeNull();
        rows.Single(row => row.UserId == "a").MeanMessageLength.Should().Be(11);
    }

    private static DialogAnalysisResult TextAgainstMediaOnly()
    {
        var start = new DateTime(2025, 1, 1, 9, 0, 0);
        var users = new List<User> { new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" } };
        var messages = new List<Message>
        {
            TestMessages.Text("1", "a", start, "hello there all"),
            PhotoMessage("2", "b", start.AddMinutes(1)),
            TestMessages.Text("3", "a", start.AddMinutes(2), "see you soon ok"),
            PhotoMessage("4", "b", start.AddMinutes(3)),
        };
        return Analyses.PrivateChat("d", "Dialog", messages, users);
    }

    private static Message PhotoMessage(string id, string fromId, DateTime date) => new()
    {
        MessageId = id,
        FromId = fromId,
        Date = date,
        Media = new Media { Type = MediaType.Photo },
    };

    private static DialogAnalysisResult SliceOfYear(DialogAnalysisResult history, int year, DateOnly today) =>
        PeriodSliceService.BuildPeriodSlice(
            history, AnalysisPeriod.OfYear(year).Bounds(today)!.Value, StatisticsSettings.Default, TestContext.Current.CancellationToken)!;

    private static Message TextMessage(string id, string fromId, DateTime date, string? replyTo = null) =>
        TestMessages.Text(id, fromId, date, "hello there", replyTo);

    private static TestTab BuildTab(DialogAnalysisResult stats) => new(stats);

    private static ScopedAppState TopKState(int topK) =>
        new() { StatisticsSettings = new StatisticsSettings { GroupTopMembers = topK } };

    private static TestTab BuildTab(DialogAnalysisResult stats, string? ownerId) => new(stats, ownerId);

    private sealed class TestTab : CountStatisticsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public TestTab(DialogAnalysisResult stats, string? ownerId) : this(stats) =>
            AppState = new ScopedAppState { User = new DtoUser { Id = ownerId ?? string.Empty } };

        public TestTab(DialogAnalysisResult stats, ScopedAppState appState) : this(stats) => AppState = appState;

        public bool GetIsGroup() => IsGroup;
        public OwnerInGroup? GetOwner() => Owner;
        public IReadOnlyList<LeaderboardRow> GetLeaderboard() => Leaderboard;
        public IReadOnlyList<AverageLengthEntry> GetAverageMessageLengths() => AverageMessageLengths;
        public IReadOnlyList<LeaderboardRow> GetTopContributors() => TopContributors;
        public string GetTopContributorColor(LeaderboardRow row) => TopContributorColor(row);

        public TableStatItem Row(string section, string name) =>
            StatsSections.Single(stats => stats.Title == section).Rows.Single(row => row.StatName == name);

        public UserMessagesStatistics MemberStatistics(string id) =>
            Statistics.UsersStatistics.Single(stats => stats.User?.Id == id);
    }
}

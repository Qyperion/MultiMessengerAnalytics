using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class ReactionStatisticsTabTests
{
    private const string CustomEmojiRow = "Custom emoji reactions";
    private const string StandardEmojiRow = "Standard emoji reactions";

    [Fact]
    public void AMessengerWithoutCustomEmoji_HasNoRowsAboutThem()
    {
        // Act
        var tab = new ReactionsTab(Analyses.Private(), customReactionEmoji: null);

        // Assert
        tab.RowNames.Should().NotContain([StandardEmojiRow, CustomEmojiRow, "Custom emoji %"]);
    }

    [Fact]
    public void AMessengerWithCustomEmoji_TellsThemFromTheStandardOnes_AndNamesThemInTheHint()
    {
        // Act
        var tab = new ReactionsTab(Analyses.Private(), customReactionEmoji: "premium emoji");

        // Assert
        tab.RowNames.Should().ContainInConsecutiveOrder(StandardEmojiRow, CustomEmojiRow, "Custom emoji %");
        tab.TooltipOf(CustomEmojiRow).Should().StartWith("Reactions using premium emoji.");
    }

    [Fact]
    public void OneReactionAtMostOnAMessage_LeavesOutTheMeanAndTheMaximumPerReactedMessage()
    {
        // Arrange
        var users = TestUsers.AliceAndBob();
        var once = Chat(DialogKind.Private, users);
        var group = Chat(DialogKind.Group, [.. users, new User { Id = "u3", FirstName = "Carol" }]);
        var stacked = new DialogAnalysisResult("c", "Chat",
            [Reacted("1", "u1", new DateTime(2024, 3, 1, 10, 0, 0), "👍", 2), Reacted("2", "u2", new DateTime(2024, 3, 1, 10, 1, 0), "😂", 1)],
            users, new StatisticsConfiguration(), DialogKind.Private);

        // Act
        var onceTab = new ReactionsTab(once, customReactionEmoji: null);
        var groupTab = new ReactionsTab(group, customReactionEmoji: null);
        var stackedTab = new ReactionsTab(stacked, customReactionEmoji: null);

        // Assert
        onceTab.Stacks.Should().BeFalse();
        onceTab.RowNames.Should().NotContain(PerReactedMessageRows).And.Contain("Messages with reactions");
        groupTab.BreakdownColumns.Should().NotContain("Avg per reacted message");
        stackedTab.Stacks.Should().BeTrue();
        stackedTab.RowNames.Should().Contain(PerReactedMessageRows);
    }

    [Fact]
    public void ASideWithoutReactions_HasNoMeanPerReactedMessageAndNoCustomShare()
    {
        // Arrange
        var date = new DateTime(2024, 3, 1, 10, 0, 0);
        List<Message> messages = [Reacted("1", "u1", date, "👍", 3), TestMessages.Text("2", "u2", date.AddMinutes(1))];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: "premium emoji");

        // Assert
        tab.CellsOf("Average reactions per reacted message").Should().Equal(NumberFormat.Average(3), "—");
        tab.CellsOf("Custom emoji %").Should().Equal("0%", "—");
        tab.CellsOf("Messages with reactions %")[1].Should().Be("0%", "the side's own messages are the base");
    }

    private static readonly string[] PerReactedMessageRows = ["Average reactions per reacted message", "Max reactions on a message"];

    [Fact]
    public void Kinds_APairShowsOnlyTheReactionsEachSideReceived()
    {
        // Act
        var tab = new ReactionsTab(Chat(DialogKind.Private, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        tab.Kinds.Select(row => row.Direction).Should().OnlyContain(direction => direction == "received");
        tab.Kinds.Select(row => row.Name).Should().Equal("Alice A", "Bob B", "All");
    }

    [Fact]
    public void Kinds_SayTheDirectionOnlyWhenTheRowsHaveBoth()
    {
        // Act
        var pair = new ReactionsTab(Chat(DialogKind.Private, TestUsers.AliceAndBob()), customReactionEmoji: null);
        var group = new ReactionsTab(Chat(DialogKind.Group, TestUsers.AliceBobCara()), customReactionEmoji: null);

        // Assert
        pair.ShowsDirections.Should().BeFalse();
        pair.Kinds.Select(pair.LabelOf).Should().Equal("Alice A", "Bob B", "All");
        group.ShowsDirections.Should().BeTrue();
        group.LabelOf(group.Kinds.First(row => row.Name == "Bob B" && row.Direction == "given")).Should().Be("Bob B · given");
    }

    [Fact]
    public void Kinds_AGroupAlsoShowsWhatEachMemberGave()
    {
        // Act
        var tab = new ReactionsTab(Chat(DialogKind.Group, TestUsers.AliceBobCara()), customReactionEmoji: null);

        // Assert
        tab.Kinds.Should().Contain(row => row.Name == "Bob B" && row.Direction == "given" && row.Counts[ReactionKind.Delight] == 1);
        tab.Kinds.Should().NotContain(row => row.Name == "All" && row.Direction == "given");
    }

    [Fact]
    public void Kinds_NameTheMemberOfEachRow_ButNotOfTheWholeChat()
    {
        // Act
        var tab = new ReactionsTab(Chat(DialogKind.Group, TestUsers.AliceBobCara()), customReactionEmoji: null);

        // Assert
        tab.Kinds.Where(row => row.Name == "Bob B").Should().OnlyContain(row => row.MemberId == "u2").And.HaveCount(2);
        tab.Kinds.Single(row => row.Name == "All").MemberId.Should().BeNull();
    }

    [Fact]
    public void KindYears_KeepOnlyTheYearsWithEnoughReactions()
    {
        // Arrange
        int enough = StatisticsConstants.Reactions.MinReactionsForKindShares;
        List<Message> messages =
        [
            Reacted("1", "u1", new DateTime(2023, 5, 1), "👍", enough),
            Reacted("2", "u2", new DateTime(2024, 5, 1), "🔥", enough - 1),
            Reacted("3", "u1", new DateTime(2025, 5, 1), "❤️", enough + 3),
        ];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        tab.Years.Select(year => year.Year).Should().Equal(2023, 2025);
        tab.ShowsYears.Should().BeTrue();
    }

    [Fact]
    public void KindBars_LeaveOutAPersonWithAFewReactions_WhomTheTableStillCounts()
    {
        // Arrange — Alice's messages draw enough reactions to split into kinds, Bob's two.
        int enough = StatisticsConstants.Reactions.MinReactionsForKindShares;
        List<Message> messages =
        [
            Reacted("1", "u1", new DateTime(2023, 5, 1), "👍", enough),
            Reacted("2", "u2", new DateTime(2023, 5, 2), "🔥", 2),
        ];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        using var _ = new AssertionScope();
        tab.Kinds.Select(row => row.Name).Should().Equal("Alice A", "Bob B", "All");
        tab.KindBars.Select(row => row.Name).Should().Equal("Alice A", "All");
        tab.Note.Should().EndWith($" Fewer than {enough} reactions get no bar, only their counts below.");
    }

    [Fact]
    public void KindBars_NoneWithoutAPersonOfEnoughReactions_AndTheNoteSaysSo()
    {
        // Arrange
        List<Message> messages = [Reacted("1", "u1", new DateTime(2023, 5, 1), "👍", 2)];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        using var _ = new AssertionScope();
        tab.Kinds.Should().NotBeEmpty();
        tab.KindBars.Should().BeEmpty();
        tab.Note.Should().EndWith(
            $" No one has {StatisticsConstants.Reactions.MinReactionsForKindShares} reactions to split, so the table only counts them.");
    }

    [Fact]
    public void KindYears_OneYearIsNoChart()
    {
        // Arrange
        List<Message> messages = [Reacted("1", "u1", new DateTime(2023, 5, 1), "👍", StatisticsConstants.Reactions.MinReactionsForKindShares)];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        tab.ShowsYears.Should().BeFalse();
    }

    [Fact]
    public void Givers_SplitAPairsGivenReactionsAndSayWhoGivesMore()
    {
        // Act
        var tab = new ReactionsTab(Chat(DialogKind.Private, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        var givers = tab.Pair!;
        givers.First.Given.Should().Be(1);
        givers.Second.Given.Should().Be(2);
        givers.Second.Share.Should().BeApproximately(2.0 / 3, 1e-9);
        givers.Second.MostGiven.Should().Contain("👍 1").And.Contain("🔥 1");
        tab.Sentence(givers).Should().Be($"Bob B gives {NumberFormat.Times(2, 1)} as many reactions as Alice A.");
    }

    [Fact]
    public void Givers_SayWhenOnlyOneSideGives()
    {
        // Arrange
        var date = new DateTime(2024, 3, 1, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", date, reactions: [new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = ["u2"] }]),
            TestMessages.Text("2", "u2", date.AddMinutes(1)),
        ];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        tab.Sentence(tab.Pair!).Should().Be("Only Bob B gives reactions.");
        tab.Pair!.First.MostGiven.Should().Be(Placeholder.Missing);
    }

    [Fact]
    public void Givers_AreLeftToTheMemberTableInAGroup()
    {
        // Act
        var tab = new ReactionsTab(Chat(DialogKind.Group, TestUsers.AliceBobCara()), customReactionEmoji: null);

        // Assert
        tab.Pair.Should().BeNull();
    }

    [Fact]
    public void Givers_NeedAKnownReactor()
    {
        // Arrange
        var date = new DateTime(2024, 3, 1, 10, 0, 0);
        List<Message> messages = [TestMessages.Text("1", "u1", date, reactions: [new Reaction { Emoji = "👍", Count = 2 }])];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        tab.Pair.Should().BeNull();
    }

    [Fact]
    public void ReactedMedia_ListsTheTypeAndSaysHowManyReachTheFloor()
    {
        // Arrange
        var date = new DateTime(2024, 3, 1, 10, 0, 0);
        List<Message> messages =
        [
            WithMedia(TestMessages.Text("1", "u1", date, "", reactions: [new Reaction { Emoji = "🔥", Count = 2 }]), MediaType.Photo),
            WithMedia(TestMessages.Text("2", "u2", date.AddMinutes(1), "", reactions: [new Reaction { Emoji = "👍", Count = 1 }]), MediaType.Video),
        ];

        // Act
        var tab = new ReactionsTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()), customReactionEmoji: null);

        // Assert
        tab.Media.Should().ContainSingle().Which.Should().Match<ReactionStatisticsTabComponent.ReactedMediaRow>(row =>
            row.Type == "Photo" && row.Reactions == "🔥 2" && row.Caption == Placeholder.Missing);
        tab.MediaNote.Should().Be("2 media files have a reaction in this chat; 1 has at least 2.");
    }

    private static Message WithMedia(Message message, MediaType type)
    {
        message.Media = new() { Type = type };
        return message;
    }

    private static DialogAnalysisResult Chat(DialogKind kind, List<User> users)
    {
        var date = new DateTime(2024, 3, 1, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", date, reactions: [new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = ["u2"] }]),
            TestMessages.Text("2", "u2", date.AddMinutes(1), reactions: [new Reaction { Emoji = "😂", Count = 1, ReactorUserIds = ["u1"] }]),
            TestMessages.Text("3", "u1", date.AddMinutes(2), reactions: [new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["u2"] }]),
        ];
        if (users.Count > 2)
            messages.Add(TestMessages.Text("4", "u3", date.AddMinutes(3)));
        return new DialogAnalysisResult("c", "Chat", messages, users, new StatisticsConfiguration(), kind);
    }

    private static Message Reacted(string id, string from, DateTime date, string emoji, int count) =>
        TestMessages.Text(id, from, date, reactions: [new Reaction { Emoji = emoji, Count = count }]);

    private sealed class ReactionsTab : ReactionStatisticsTabComponent
    {
        public ReactionsTab(DialogAnalysisResult stats, string? customReactionEmoji)
        {
            Statistics = stats;
            AppState = new ScopedAppState();
            AppState.Services.DataProvider = new FakeDataProvider { CustomReactionEmoji = customReactionEmoji };
            OnParametersSet();
        }

        public IReadOnlyList<string> RowNames => [.. TableStats.Select(row => row.StatName)];

        public IReadOnlyList<string> CellsOf(string rowName) =>
            [.. UsersStatistics.Select(TableStats.Single(row => row.StatName == rowName).ValueFunc)];

        public bool Stacks => StacksReactions;

        public IReadOnlyList<string> BreakdownColumns => ReactionsBreakdown.ColumnTitles;

        public string? TooltipOf(string rowName) => TableStats.Single(row => row.StatName == rowName).Tooltip;

        public IReadOnlyList<ReactionKindRow> Kinds => KindRows;

        public IReadOnlyList<ReactionKindRow> KindBars => KindBarRows;

        public string Note => KindsNote;

        public bool ShowsDirections => ShowsKindDirections;

        public string LabelOf(ReactionKindRow row) => KindLabel(row);

        public IReadOnlyList<YearReactionKinds> Years => KindYears;

        public bool ShowsYears => HasKindYears;

        public GivenPair? Pair => Givers;

        public string Sentence(GivenPair pair) => GenerositySentence(pair);

        public IReadOnlyList<ReactedMediaRow> Media => ReactedMediaRows;

        public string MediaNote => ReactedMediaNote;
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class MemberProfileTabTests
{
    [Fact]
    public void Profile_DefaultsToBusiestMember()
    {
        // Arrange & Act
        var stats = Analyses.Group(8, mentions: true);
        var tab = BuildTab(stats);

        // Assert
        tab.SelectedId.Should().Be(BusiestMemberId(stats));
        tab.GetProfile().Should().NotBeNull();
    }

    [Fact]
    public void Profile_ForBusiestMember_PopulatesEverySection()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8, mentions: true));

        // Act
        var profile = tab.GetProfile()!;

        // Assert
        profile.Messages.Should().BeGreaterThan(0);
        profile.Share.Should().BeInRange(0, 1);
        profile.ActiveDays.Should().BeGreaterThan(0);
        profile.HourActivity.Lines.Should().BeEmpty();
        profile.HourActivity.Bars.Should().ContainSingle().Which.Shares.Sum().Should().BeApproximately(100, 1e-9);
        profile.TopWords.Should().NotBeEmpty();
    }

    [Fact]
    public void QuestionRate_OfAMemberWhoWroteNoText_IsADash()
    {
        // Arrange
        var date = new DateTime(2024, 1, 5, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", date, "ready?"),
            new() { MessageId = "2", FromId = "u2", Date = date.AddMinutes(1), Media = new Media { Type = MediaType.Photo } },
        ];
        var tab = BuildTab(new DialogAnalysisResult(
            "g", "Group", messages, TestUsers.AliceBobCara(), new StatisticsConfiguration(), DialogKind.Group));

        // Act
        tab.SelectedId = "u1";
        string writer = tab.GetProfile()!.QuestionRateText;
        tab.SelectedId = "u2";
        string sender = tab.GetProfile()!.QuestionRateText;

        // Assert
        writer.Should().StartWith("100");
        sender.Should().Be("—");
    }

    [Fact]
    public void SwitchingMember_ReDerivesTheSlice()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8, mentions: true));
        var busiest = tab.GetProfile()!;

        tab.SelectedId = tab.Options[1].Id;

        // Act
        var runnerUp = tab.GetProfile()!;

        // Assert
        runnerUp.HourActivity.Bars.Single().Name.Should().NotBe(busiest.HourActivity.Bars.Single().Name);
        busiest.Messages.Should().BeGreaterThanOrEqualTo(runnerUp.Messages);
    }

    [Fact]
    public void HourChart_OfAMemberTheLegendFolds_TakesAMutedShadeInsteadOfTheOthersGray()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(UserColorsPalette.TopColorCount + 2));
        var busiestColor = tab.GetHourChartColors().Single();

        // Act
        tab.SelectedId = tab.Options[^1].Id;
        var quietestColor = tab.GetHourChartColors().Single();

        // Assert
        busiestColor.Should().Be(UserColorsPalette.Series[0]);
        quietestColor.Should().Be(UserColorsPalette.OutsideLegend[0]);
    }

    [Fact]
    public void TopWords_SkipWordsShorterThanTheWordsTabDefault()
    {
        // Arrange
        var tab = BuildTab(BuildChattyGroup("и и и в в на на hello hello world"));

        // Act
        var words = tab.GetProfile()!.TopWords.Select(word => word.Word).ToList();

        // Assert
        words.Should().Equal("hello", "world");
    }

    [Fact]
    public void RequestedMember_OpensThatMembersProfile()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8, mentions: true));
        var requested = tab.Options[3].Id;

        // Act
        tab.Request(requested);

        // Assert
        tab.SelectedId.Should().Be(requested);
    }

    [Fact]
    public void RequestedMember_OutsideTheConversation_KeepsTheShownProfile()
    {
        // Arrange
        var stats = Analyses.Group(8, mentions: true);
        var tab = BuildTab(stats);

        // Act
        tab.Request("nobody");

        // Assert
        tab.SelectedId.Should().Be(BusiestMemberId(stats));
    }

    [Fact]
    public void PickingAMember_SurvivesARenderThatStillCarriesTheOlderRequest()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8, mentions: true));
        tab.Request(tab.Options[3].Id);
        var picked = tab.Options[1].Id;

        // Act
        tab.Pick(picked);
        tab.Rerender();

        // Assert
        tab.SelectedId.Should().Be(picked);
    }

    [Fact]
    public void PickingAMember_ReportsItToThePage()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8, mentions: true));
        var reported = new List<string>();
        tab.ProfileLinks = new MemberProfileLinks("g", AnalysisPeriod.AllTime, tab.Options.Select(option => option.Id), reported.Add);
        var picked = tab.Options[1].Id;

        // Act
        tab.Pick(picked);
        tab.Pick(picked);

        // Assert
        reported.Should().Equal(picked);
    }

    [Fact]
    public void FirstMessage_ReadsOnFromTheMembersEarliestMessage()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());

        // Act
        var target = tab.SelectFirstTarget()!;

        // Assert
        target.MessageId.Should().Be("a-first");
        target.Alignment.Should().Be(ScrollAlignment.Start);
        target.Title.Should().StartWith("First message · ");
    }

    [Fact]
    public void LastMessage_OpensOnTheMembersLatestMessage_AmongItsNeighbours()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());

        // Act
        var target = tab.SelectLastTarget()!;

        // Assert
        target.MessageId.Should().Be("a-last");
        target.Alignment.Should().Be(ScrollAlignment.Center);
        target.Title.Should().StartWith("Last message · ");
    }

    [Fact]
    public void FirstAndLastMessage_OfMessagesSentInOneSecond_FollowTheOrderTheyWereSentIn()
    {
        // Arrange
        var sent = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        List<Message> album = [.. new[] { "10", "9", "11" }.Select(id => TestMessages.Text(id, "a", sent, $"photo {id}"))];
        var users = new List<User> { new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" } };

        // Act
        var tab = BuildTab(new DialogAnalysisResult("s", "Album", album, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        tab.SelectFirstTarget()!.MessageId.Should().Be("9");
        tab.SelectLastTarget()!.MessageId.Should().Be("11");
    }

    [Fact]
    public void FirstAndLastMessage_FollowTheSelectedMember()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());

        // Act
        tab.Pick("b");

        // Assert
        tab.SelectFirstTarget()!.MessageId.Should().Be("b-first");
        tab.SelectLastTarget()!.MessageId.Should().Be("b-last");
    }

    [Fact]
    public void FirstAndLastMessage_InAPeriod_StayInsideThePeriod()
    {
        // Arrange
        var slice = PeriodSliceService.BuildPeriodSlice(
            BuildInterleavedGroup(), AnalysisPeriod.OfYear(2023).Bounds(new DateOnly(2026, 10, 15))!.Value,
            StatisticsSettings.Default, TestContext.Current.CancellationToken)!;
        var tab = BuildTab(slice);
        tab.Pick("a");

        // Act
        var first = tab.SelectFirstTarget()!;
        var last = tab.SelectLastTarget()!;

        // Assert
        first.MessageId.Should().Be("a-2023-first");
        last.MessageId.Should().Be("a-2023-last");
    }

    [Fact]
    public void DegenerateGroup_OffersNoFirstOrLastMessageLink()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.DegenerateGroup());

        // Assert
        tab.SelectFirstTarget().Should().BeNull();
        tab.SelectLastTarget().Should().BeNull();
    }

    [Fact]
    public void PickingAnotherMember_ClosesTheOpenPanel()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());
        tab.Open(tab.SelectFirstTarget()!);

        // Act
        tab.Pick("b");

        // Assert
        tab.Context.Should().BeNull();
    }

    [Fact]
    public void RequestingAnotherMember_ClosesTheOpenPanel()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());
        tab.Open(tab.SelectFirstTarget()!);

        // Act
        tab.Request("b");

        // Assert
        tab.SelectedId.Should().Be("b");
        tab.Context.Should().BeNull();
    }

    [Fact]
    public void ANewAnalysis_ClosesTheOpenPanel()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());
        tab.Open(tab.SelectLastTarget()!);

        // Act
        tab.Show(BuildInterleavedGroup());

        // Assert
        tab.Context.Should().BeNull();
    }

    [Fact]
    public void ThePageShowingAnotherTab_ClosesTheOpenPanel()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());
        var flips = new StatTabFlips();
        tab.PageTabFlips = flips;
        tab.Rerender();
        tab.Open(tab.SelectFirstTarget()!);

        // Act
        flips.Notify();

        // Assert
        tab.Context.Should().BeNull();
    }

    [Fact]
    public void ARenderOfTheSameMember_KeepsTheOpenPanel()
    {
        // Arrange
        var tab = BuildTab(BuildInterleavedGroup());
        var target = tab.SelectLastTarget()!;
        tab.Open(target);

        // Act
        tab.Rerender();

        // Assert
        tab.Context.Should().BeSameAs(target);
    }

    private static TestTab BuildTab(DialogAnalysisResult stats) => new(stats);

    private static string BusiestMemberId(DialogAnalysisResult stats) => stats.UsersStatistics
        .Where(user => user.User != null)
        .OrderByDescending(user => user.CountStatistics.MessagesCount)
        .First().MemberId;

    private static DialogAnalysisResult BuildChattyGroup(string text)
    {
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        var users = new List<User> { new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" } };
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", start, text),
            TestMessages.Text("m2", "a", start.AddMinutes(1), text),
            TestMessages.Text("m3", "b", start.AddMinutes(2), "ok"),
        };
        return new DialogAnalysisResult("c", "Chatty", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    // Listed out of date order so the pick rests on dates, not on the list's order; "a" is the busiest.
    private static DialogAnalysisResult BuildInterleavedGroup()
    {
        var users = new List<User> { new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" } };
        var messages = new List<Message>
        {
            TestMessages.Text("a-2023-last", "a", new DateTime(2023, 11, 20, 18, 0, 0, DateTimeKind.Utc), "later in the year"),
            TestMessages.Text("b-first", "b", new DateTime(2022, 3, 2, 10, 0, 0, DateTimeKind.Utc), "hello"),
            TestMessages.Text("a-last", "a", new DateTime(2024, 2, 1, 12, 0, 0, DateTimeKind.Utc), "the very last one"),
            TestMessages.Text("a-first", "a", new DateTime(2022, 3, 1, 9, 0, 0, DateTimeKind.Utc), "the very first one"),
            TestMessages.Text("a-2023-first", "a", new DateTime(2023, 1, 5, 12, 0, 0, DateTimeKind.Utc), "early in the year"),
            TestMessages.Text("b-last", "b", new DateTime(2023, 6, 1, 15, 0, 0, DateTimeKind.Utc), "bye"),
            TestMessages.Text("a-2022-mid", "a", new DateTime(2022, 8, 1, 9, 0, 0, DateTimeKind.Utc), "in between"),
        };
        return new DialogAnalysisResult("i", "Interleaved", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private sealed class TestTab : MemberProfileTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            OnParametersSet();
        }

        public string? SelectedId
        {
            get => SelectedMemberId;
            set => SelectedMemberId = value;
        }

        public void Request(string memberId)
        {
            RequestedMemberId = memberId;
            OnParametersSet();
        }

        public void Pick(string memberId) => OnMemberPicked(memberId);

        public void Rerender() => OnParametersSet();

        public void Show(DialogAnalysisResult stats)
        {
            Statistics = stats;
            OnParametersSet();
        }

        public void Open(ConversationTarget target) => ContextPanel.Show(target);

        public ConversationTarget? Context => ContextPanel.Target;

        public IReadOnlyList<MemberOption> Options => MemberOptions;
        public MemberProfileView? GetProfile() => Profile;
        public IEnumerable<string> GetHourChartColors() => Profile!.HourActivity.Bars.Select(bar => bar.Color);
        public ConversationTarget? SelectFirstTarget() => FirstMessageTarget;
        public ConversationTarget? SelectLastTarget() => LastMessageTarget;
    }
}

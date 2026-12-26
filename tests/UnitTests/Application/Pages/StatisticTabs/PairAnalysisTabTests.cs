using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class PairAnalysisTabTests
{
    [Fact]
    public async Task Pickers_DefaultToTheTwoBusiestMembers()
    {
        // Arrange
        var stats = Analyses.Group(8, mentions: true);
        var tab = await BuildTabAsync(stats);

        // Act
        var (busiest, runnerUp) = TwoBusiest(stats);

        // Assert
        tab.SelectedIdA.Should().Be(busiest);
        tab.SelectedIdB.Should().Be(runnerUp);
        tab.SelectedIdA.Should().NotBe(tab.SelectedIdB);
    }

    [Fact]
    public async Task SelectedPair_RendersAsAPrivateSlice_OfExactlyTheirMessages()
    {
        // Arrange
        var stats = Analyses.Group(8, mentions: true);
        var tab = await BuildTabAsync(stats);

        // Act
        var result = tab.Result;

        // Assert
        result.Should().NotBeNull();
        result!.DialogKind.Should().Be(DialogKind.Private);
        result.Users.Select(user => user.Id).Should().BeEquivalentTo([tab.SelectedIdA, tab.SelectedIdB]);
        result.Messages.Should().OnlyContain(message => message.FromId == tab.SelectedIdA || message.FromId == tab.SelectedIdB);
    }

    [Fact]
    public async Task ChangingAMember_ReDerivesTheSliceForTheNewPair()
    {
        // Arrange
        var stats = Analyses.Group(8, mentions: true);
        var tab = await BuildTabAsync(stats);
        var originalB = tab.SelectedIdB;

        var third = tab.Options[2].Id;

        // Act
        await tab.SelectA(third);

        // Assert
        tab.SelectedIdA.Should().Be(third);
        tab.Result!.Users.Select(user => user.Id).Should().BeEquivalentTo([third, originalB]);
    }

    [Fact]
    public async Task PickingTheCounterpart_BumpsTheOtherSelectionSoTheyStayDistinct()
    {
        // Arrange
        var stats = Analyses.Group(8, mentions: true);
        var tab = await BuildTabAsync(stats);
        var currentA = tab.SelectedIdA;

        // Act
        await tab.SelectB(currentA!);

        // Assert
        tab.SelectedIdB.Should().Be(currentA);
        tab.SelectedIdA.Should().NotBe(currentA);
        tab.Result!.Users.Should().HaveCount(2);
    }

    [Fact]
    public async Task GoingBackToThePairShown_WhileAnotherIsComputed_KeepsThePairThePickersName()
    {
        // Arrange
        var tab = await BuildTabAsync(Analyses.Group(8, mentions: true));
        var shownB = tab.SelectedIdB!;

        // Act
        var inFlight = tab.SelectB(tab.Options[2].Id);
        await tab.SelectB(shownB);
        await inFlight;

        // Assert
        tab.Computing.Should().BeFalse();
        tab.Result!.Users.Select(user => user.Id).Should().BeEquivalentTo([tab.SelectedIdA, shownB]);
    }

    [Fact]
    public async Task ThePickedPair_AndTheTabOpenUnderIt_AreKeptForTheNextPeriod()
    {
        // Arrange
        var page = new CardViews();
        var stats = Analyses.Group(8, mentions: true);
        var before = await BuildTabAsync(stats, page);
        var picked = (A: before.Options[4].Id, B: before.Options[5].Id);

        // Act
        await before.SelectA(picked.A);
        await before.SelectB(picked.B);
        before.OpenTab = "words";
        var after = await BuildTabAsync(stats, page);

        // Assert
        (after.SelectedIdA, after.SelectedIdB).Should().Be(picked);
        after.Result!.Users.Select(user => user.Id).Should().BeEquivalentTo([picked.A, picked.B]);
        after.OpenTab.Should().Be("words");
    }

    [Fact]
    public async Task APeriodWithoutOneOfThePair_ShowsTheBusiestInstead_AndThePairComesBackAfterIt()
    {
        // Arrange
        var page = new CardViews();
        var stats = Analyses.Group(8, mentions: true);
        var before = await BuildTabAsync(stats, page);
        var (gone, stays) = (before.Options[4].Id, before.Options[5].Id);
        await before.SelectA(gone);
        await before.SelectB(stays);
        var withoutOne = new DialogAnalysisResult(
            stats.TargetDialogId, stats.TargetDialogName, [.. stats.Messages.Where(message => message.FromId != gone)],
            stats.Users, stats.Configuration, DialogKind.Group);

        // Act
        var period = await BuildTabAsync(withoutOne, page);
        await period.SelectA(period.SelectedIdA!);
        var after = await BuildTabAsync(stats, page);
        var anotherSecond = period.Options[6].Id;
        await (await BuildTabAsync(withoutOne, page)).SelectB(anotherSecond);
        var withAnotherSecond = await BuildTabAsync(stats, page);

        // Assert
        (period.SelectedIdA, period.SelectedIdB).Should().Be((period.Options[0].Id, stays));
        (after.SelectedIdA, after.SelectedIdB).Should().Be((gone, stays), "a picker that answers its own value back chose no one");
        (withAnotherSecond.SelectedIdA, withAnotherSecond.SelectedIdB).Should().Be((gone, anotherSecond), "nobody chose who stands in for the first");
    }

    [Fact]
    public async Task WhoeverStandsInForAnAbsentMember_Stays_WhenTheOtherOneIsChanged()
    {
        // Arrange
        var stats = Analyses.Group(8, mentions: true);
        var page = new CardViews();
        var allTime = await BuildTabAsync(stats, page);
        var (absent, other) = (allTime.Options[5].Id, allTime.Options[0].Id);
        await allTime.SelectA(absent);
        await allTime.SelectB(other);
        var period = await BuildTabAsync(
            new DialogAnalysisResult(
                stats.TargetDialogId, stats.TargetDialogName, [.. stats.Messages.Where(message => message.FromId != absent)],
                stats.Users, stats.Configuration, DialogKind.Group),
            page);
        var standIn = period.SelectedIdA;
        var next = period.Options.Last(option => option.Id != standIn).Id;

        // Act
        await period.SelectB(next);
        await period.InitAsync();

        // Assert
        (period.SelectedIdA, period.SelectedIdB).Should().Be((standIn, next));
        standIn.Should().NotBe(absent);
    }

    [Fact]
    public async Task WithoutAPick_EachPeriodOpensOnItsOwnTwoBusiest()
    {
        // Arrange
        var page = new CardViews();
        var stats = Analyses.Group(8, mentions: true);
        var whole = await BuildTabAsync(stats, page);
        var busiest = whole.SelectedIdA;

        // Act
        var period = await BuildTabAsync(
            new DialogAnalysisResult(
                stats.TargetDialogId, stats.TargetDialogName, [.. stats.Messages.Where(message => message.FromId != busiest)],
                stats.Users, stats.Configuration, DialogKind.Group),
            page);

        // Assert
        (period.SelectedIdA, period.SelectedIdB).Should().Be((period.Options[0].Id, period.Options[1].Id));
    }

    [Fact]
    public async Task DegenerateGroup_HasNoPairToCompare_AndRendersNoSlice()
    {
        // Arrange & Act
        var tab = await BuildTabAsync(Analyses.DegenerateGroup());

        // Assert
        tab.HasMembersFlag.Should().BeFalse();
        tab.Options.Should().BeEmpty();
        tab.SelectedIdA.Should().BeNull();
        tab.SelectedIdB.Should().BeNull();
        tab.Result.Should().BeNull();
    }

    private static async Task<TestTab> BuildTabAsync(DialogAnalysisResult stats, CardViews? page = null)
    {
        var tab = new TestTab(stats) { PageCardViews = page };
        await tab.InitAsync();
        return tab;
    }

    private static (string Busiest, string RunnerUp) TwoBusiest(DialogAnalysisResult stats)
    {
        var top = stats.UsersStatistics
            .Where(user => user.User != null)
            .OrderByDescending(user => user.CountStatistics.MessagesCount)
            .Take(2)
            .Select(user => user.MemberId)
            .ToList();
        return (top[0], top[1]);
    }

    private sealed class TestTab : PairAnalysisTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            PairSliceService = new PairSliceService();
        }

        public async Task InitAsync()
        {
            OnParametersSet();
            await OnParametersSetAsync();
        }

        public string? SelectedIdA => SelectedMemberIdA;
        public string? SelectedIdB => SelectedMemberIdB;
        public IReadOnlyList<MemberOption> Options => MemberOptions;
        public DialogAnalysisResult? Result => PairResult;
        public bool Computing => IsComputing;

        public string OpenTab
        {
            get => PairTabKey;
            set => PairTabKey = value;
        }

        public bool HasMembersFlag => HasMembers;

        public Task SelectA(string userId) => OnMemberAChanged(userId);
        public Task SelectB(string userId) => OnMemberBChanged(userId);
    }
}

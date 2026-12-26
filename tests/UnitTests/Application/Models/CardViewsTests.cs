using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

using RosterView = MultiMessengerAnalytics.Application.Pages.StatisticTabs.MembersTabComponent.RosterView;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class CardViewsTests
{
    [Fact]
    public void Get_GivesTheFallback_UntilTheCardIsSwitched_AndAfterAClear()
    {
        // Arrange
        var views = new CardViews();

        // Act
        var before = views.Get("card", RosterView.Lifelines);
        views.Set("card", RosterView.Strips);
        var kept = views.Get("card", RosterView.Lifelines);
        views.Clear();

        // Assert
        before.Should().Be(RosterView.Lifelines);
        kept.Should().Be(RosterView.Strips);
        views.Get("card", RosterView.Lifelines).Should().Be(RosterView.Lifelines);
    }

    [Fact]
    public void RebuiltTab_OpensOnTheViewTheCardWasLeftIn()
    {
        // Arrange
        var page = new CardViews();
        var stats = Analyses.Group(8);
        var before = new RosterTab(stats, page) { View = RosterView.Strips };

        // Act
        var after = new RosterTab(stats, page);

        // Assert
        before.View.Should().Be(RosterView.Strips);
        after.View.Should().Be(RosterView.Strips);
    }

    [Fact]
    public void NewCard_OpensOnItsDefault_WhenAnotherCardWasSwitched()
    {
        // Arrange
        var page = new CardViews();
        _ = new RosterTab(Analyses.Group(8), page) { View = RosterView.Table };

        // Act
        var volume = new VolumeTab(ShortChat(), page);

        // Assert — no period of a chat of ten messages holds enough of them not to be faded, so it starts on Year.
        volume.Grouping.Should().Be(ActivityChartGrouping.Year);
        volume.View.Should().Be(VolumeTrendsTabComponent.MessagesPerPeriodView.Volume);
    }

    [Fact]
    public void KeptStep_FallsBackToTheDefault_WhereItWouldBeTooDense()
    {
        // Arrange
        var page = new CardViews();
        _ = new VolumeTab(ShortChat(), page) { Grouping = ActivityChartGrouping.Day };

        // Act
        var longer = new VolumeTab(LongChat(), page);
        var shortAgain = new VolumeTab(ShortChat(), page);

        // Assert
        longer.IsDisabled(ActivityChartGrouping.Day).Should().BeTrue();
        longer.Grouping.Should().Be(ActivityChartGrouping.Year, "a chat of twelve messages starts on Year");
        shortAgain.Grouping.Should().Be(ActivityChartGrouping.Day);
    }

    [Fact]
    public void TabsWithoutAPage_KeepTheirOwnViews()
    {
        // Arrange
        var first = new RosterTab(Analyses.Group(8), page: null) { View = RosterView.Strips };

        // Act
        var second = new RosterTab(Analyses.Group(8), page: null);

        // Assert
        first.View.Should().Be(RosterView.Strips);
        second.View.Should().Be(RosterView.Lifelines);
    }

    private static DialogAnalysisResult ShortChat() => PrivateChat(messages: 10, daysApart: 1);

    private static DialogAnalysisResult LongChat() =>
        PrivateChat(messages: 12, daysApart: StatisticsDisplayConstants.Activity.MaxChartPoints / 10);

    private static DialogAnalysisResult PrivateChat(int messages, int daysApart) => Analyses.PrivateChat(
        "d",
        "d",
        [
            .. Enumerable.Range(0, messages).Select(i => new Message
            {
                FromId = i % 2 == 0 ? "1" : "2",
                Text = "привет",
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2021, 1, 1).AddDays(i * daysApart),
            }),
        ],
        MessagesBuilder.Authors());

    private sealed class RosterTab : MembersTabComponent
    {
        public RosterTab(DialogAnalysisResult stats, CardViews? page)
        {
            Statistics = stats;
            PageCardViews = page;
        }

        public RosterView View
        {
            get => ActiveMembersView;
            init => ActiveMembersView = value;
        }
    }

    private sealed class VolumeTab : VolumeTrendsTabComponent
    {
        public VolumeTab(DialogAnalysisResult stats, CardViews page)
        {
            Statistics = stats;
            PageCardViews = page;
        }

        public ActivityChartGrouping Grouping
        {
            get => SelectedGrouping;
            init => SelectedGrouping = value;
        }

        public MessagesPerPeriodView View => MessagesView;

        public bool IsDisabled(ActivityChartGrouping grouping) => IsGroupingDisabled(grouping);
    }
}

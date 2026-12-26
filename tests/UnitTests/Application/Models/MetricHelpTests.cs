using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MetricHelpTests
{
    private static readonly MetricHelpContext Defaults = MetricHelpContext.Of(StatisticsSettings.Default);

    private static readonly MetricHelpContext Changed = MetricHelpContext.Of(new StatisticsSettings
    {
        SessionPauseMinutes = 45,
        InitiativeGapHours = 8,
        MonologueMinLength = 4,
        MicroMessageMaxLength = 7,
        LongMessageMinLength = 300,
        RapidFireMaxGapSeconds = 20,
        RapidFireMinBurstSize = 4,
        RapidFireMaxMedianWords = 6,
        DayStartHour = 5,
        ErrWindowPosts = 40,
        MinViewsForRateMetrics = 250,
        GlobalMinMessagesPerChat = 25,
        GlobalMinMessagesPerLeague = 60,
    });

    [Fact]
    public void EveryMetricKey_HasExactlyOneEntry() =>
        MetricHelp.Entries.Select(entry => entry.Key).Should().BeEquivalentTo(Enum.GetValues<MetricKey>());

    [Fact]
    public void Entries_HaveAUniqueName_AMeaning_AnExplanation_AndThePlacesThatShowThem()
    {
        // Act & Assert
        MetricHelp.Entries.Select(entry => entry.Name).Should().OnlyHaveUniqueItems();
        MetricHelp.Entries.Should().AllSatisfy(entry =>
        {
            entry.Meaning.Should().EndWith(".", entry.Name);
            entry.Explanation(Defaults).Should().EndWith(".", entry.Name);
            MetricHelp.Hint(entry.Key, Defaults).Should().EndWith(".", entry.Name);
            entry.Places.Should().NotBeNullOrWhiteSpace(entry.Name);
        });
    }

    [Fact]
    public void AShorterHint_LeavesTheWholeExplanationToTheGlossary()
    {
        // Act
        var shortened = MetricHelp.Entries.Where(entry => entry.Hint is not null).ToList();

        // Assert
        shortened.Should().NotBeEmpty();
        shortened.Should().AllSatisfy(entry =>
            entry.Explanation(Defaults).Length.Should().BeGreaterThan(MetricHelp.Hint(entry.Key, Defaults).Length, entry.Name));
        GlossaryView.Build(GlossaryScope.All, search: null, Defaults).SelectMany(section => section.Rows)
            .Single(row => row.Entry.Key == MetricKey.Era).Explanation
            .Should().Be(MetricHelp.Of(MetricKey.Era).Explanation(Defaults)).And.Contain("no forecast is drawn");
    }

    private const string GlobalPage = "Global";

    private static readonly HashSet<string> PlacesOutsideTheTabs =
        ["Year Wrapped", "Global statistics", "Key takeaways", "Comparison tables of a private chat"];

    private static readonly HashSet<string> CardsOfATab = ["Highlights → Busiest hour (groups)"];

    [Fact]
    public void Places_NameTabsAsTheirPagesDo()
    {
        // Act
        var unknown = MetricHelp.Entries
            .SelectMany(entry => entry.Places.Split(" · ").Select(place => (entry.Section, entry.Name, Place: place)))
            .Where(item => !PlacesOutsideTheTabs.Contains(item.Place) && !CardsOfATab.Contains(item.Place) && !IsTab(item.Section, item.Place))
            .Select(item => $"{item.Name}: {item.Place}");

        // Assert
        unknown.Should().BeEmpty();
    }

    [Theory]
    [InlineData(MetricKey.BalanceScore, "Global → Relationships → Leagues")]
    [InlineData(MetricKey.VocabularyRichness, "Global → Chats", "Global → Relationships → Style & language")]
    [InlineData(MetricKey.LongestSilence, "Highlights")]
    [InlineData(MetricKey.StyleSimilarity, "Global → Relationships → Style & language")]
    [InlineData(MetricKey.MyInitiative, "Relationships → Leagues")]
    public void Places_NameEveryTabThatShowsTheMetric(MetricKey metric, params string[] places) =>
        MetricHelp.Of(metric).Places.Split(" · ").Should().Contain(places);

    // In the Global section the page is named once, before the first tab of the list.
    private static bool IsTab(GlossarySection section, string place)
    {
        var path = place.Split(" → ");
        bool namesGlobal = path[0] == GlobalPage;
        var tabs = namesGlobal || section == GlossarySection.Global ? GlobalTabs.All
            : section == GlossarySection.Channels ? ChannelStatTabs.All
            : DialogStatTabs.All;

        foreach (string title in namesGlobal ? path[1..] : path)
        {
            if (tabs.FirstOrDefault(tab => tab.Title == title) is not { } tab)
                return false;

            tabs = tab.Children;
        }

        return true;
    }

    private sealed class GlobalTabs : GlobalStatisticsComponent
    {
        public static IReadOnlyList<StatTabDefinition> All => TabDefinitions;
    }

    [Fact]
    public void AMetricWithoutAThreshold_ReadsTheSameUnderAnySettings() =>
        MetricHelp.Entries.Where(entry => entry.Threshold is null).Should().AllSatisfy(entry =>
        {
            entry.Explanation(Changed).Should().Be(entry.Explanation(Defaults), entry.Name);
            MetricHelp.Hint(entry.Key, Changed).Should().Be(MetricHelp.Hint(entry.Key, Defaults), entry.Name);
        });

    [Fact]
    public void AThreshold_ShowsTheGivenSettings()
    {
        foreach (var entry in MetricHelp.Entries)
        {
            if (entry.Threshold is { } threshold)
                threshold.Value(Changed).Should().NotBe(threshold.Value(Defaults), entry.Name);
        }
    }

    [Fact]
    public void Hints_NameTheThresholdsOfTheGivenSettings()
    {
        // Act & Assert
        MetricHelp.Hint(MetricKey.DayStart, Changed).Should().StartWith("A day starts at 05:00");
        MetricHelp.Hint(MetricKey.Session, Changed).Should().Contain("a pause of at least 45 min");
        MetricHelp.Hint(MetricKey.Initiative, Changed).Should().Contain("silence of at least 8 h");
        MetricHelp.Hint(MetricKey.WritingEffort, Changed).Should().Contain("long (≥300 chars)");
        MetricHelp.Hint(MetricKey.RapidFire, Changed).Should().Contain("at least 4 text messages in a row")
            .And.Contain("at most 6 words").And.Contain("gaps up to 20 s");
        MetricHelp.Hint(MetricKey.EngagementRate, Changed).Should().EndWith("averaged over posts with at least 250 views.");
        MetricHelp.Hint(MetricKey.ReachRate, Changed).Should().StartWith("Average views of the last 40 posts ÷ today's");
        MetricHelp.Hint(MetricKey.RankingFloor, Changed).Should().StartWith("Chats under 25 messages");
        MetricHelp.Hint(MetricKey.LeagueFloor, Changed).Should().StartWith("Chats under 60 messages are left out of the leagues");
    }

    [Fact]
    public void AFloorOfZero_IsSaidToBeOff()
    {
        // Arrange
        using var _ = CultureScope.Invariant();
        var off = MetricHelpContext.Of(StatisticsSettings.Default with { GlobalMinMessagesPerChat = 0, GlobalMinMessagesPerLeague = 0 });

        // Act & Assert
        MetricHelp.Hint(MetricKey.RankingFloor, off).Should().StartWith("The floor is off: it hides no chat from the chat table");
        MetricHelp.Hint(MetricKey.LeagueFloor, off).Should().Be(
            "The floor is off: it leaves no chat out of the leagues on Relationships. The steadiest and burstiest chats take those from 1,000 messages up.");
    }

    [Theory]
    [InlineData(60, "1,000 messages")]
    [InlineData(2_000, "2,000 messages")]
    public void LeagueFloor_NamesTheHigherFloorOfTheRhythmLeague(int leagueFloor, string rhythmFloor)
    {
        // Arrange
        using var _ = CultureScope.Invariant();

        // Act
        var help = MetricHelp.Of(MetricKey.LeagueFloor).Explanation(Defaults with { LeagueFloor = leagueFloor });

        // Assert
        help.Should().EndWith($"The steadiest and burstiest chats take those from {rhythmFloor} up.");
    }

    [Fact]
    public void WritingEffortHint_ReadsTheEvenWeightsAsHalves() =>
        MetricHelp.Hint(MetricKey.WritingEffort, Defaults).Should()
            .StartWith("Half comes from the average message length (full from 250 chars up), half from the share of long");

    [Fact]
    public void DayHint_AtMidnight_CallsTheDayACalendarDay()
    {
        // Arrange
        var midnight = MetricHelpContext.Of(StatisticsSettings.Default with { DayStartHour = 0 });

        // Act
        var hint = MetricHelp.Hint(MetricKey.DayStart, midnight);

        // Assert
        hint.Should().StartWith("A day is a calendar day, midnight to midnight.").And.NotContain("not at midnight");
    }

    [Fact]
    public void HintWithoutSettings_RefusesAMetricThatRestsOnOne()
    {
        // Act
        var act = () => MetricHelp.Hint(MetricKey.Session);

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void VocabularyRichnessHint_NamesItsWindow_AndThatAShorterTextHasNoValue()
    {
        // Act
        var hint = MetricHelp.Hint(MetricKey.VocabularyRichness);

        // Assert
        var window = NumberFormat.Integer(StatisticsConstants.Vocabulary.RichnessWindowWords);
        hint.Should().Contain($"every run of {window} words in a row")
            .And.Contain($"fewer than {window} words have no value");
    }

    [Fact]
    public void HintWithoutSettings_IsTheEntrysExplanation() =>
        MetricHelp.Hint(MetricKey.Synchrony).Should().Be(MetricHelp.Of(MetricKey.Synchrony).Explanation(Defaults));

    [Fact]
    public void SettingsHref_LeadsToTheSectionOfTheThreshold()
    {
        // Act & Assert
        MetricHelp.SettingsHref(MetricKey.DayStart).Should().Be(AppRoutes.DayStartSetting);
        MetricHelp.SettingsHref(MetricKey.Session).Should().Be(AppRoutes.StatisticsSettings);
        MetricHelp.SettingsHref(MetricKey.Synchrony).Should().BeNull();
    }
}

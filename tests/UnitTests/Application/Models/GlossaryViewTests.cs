using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class GlossaryViewTests
{
    private static readonly MetricHelpContext Defaults = MetricHelpContext.Of(StatisticsSettings.Default);

    [Theory]
    [InlineData(GlossaryScope.All, new[] { GlossarySection.Chats, GlossarySection.Groups, GlossarySection.Channels, GlossarySection.Global })]
    [InlineData(GlossaryScope.PrivateChats, new[] { GlossarySection.Chats })]
    [InlineData(GlossaryScope.Groups, new[] { GlossarySection.Chats, GlossarySection.Groups })]
    [InlineData(GlossaryScope.Channels, new[] { GlossarySection.Channels })]
    [InlineData(GlossaryScope.Global, new[] { GlossarySection.Global })]
    public void Build_ShowsTheSectionsOfTheScope_InGlossaryOrder(GlossaryScope scope, GlossarySection[] expected) =>
        GlossaryView.Build(scope, search: null, Defaults).Select(section => section.Title).Should().Equal(expected.Select(GlossaryView.SectionTitle));

    [Fact]
    public void AMessengerWithoutChannels_HasNoChannelsScopeOrSection()
    {
        // Arrange
        Func<ConversationKinds, bool> offers = kind => kind is ConversationKinds.Private or ConversationKinds.Groups;

        // Act
        var sections = GlossaryView.Build(GlossaryScope.All, search: null, Defaults, offers).Select(section => section.Title);
        var scopes = GlossaryView.ScopesOf(offers);

        // Assert
        sections.Should().Equal("Private chats and groups", "Groups only", "Global statistics");
        scopes.Should().NotContain(GlossaryScope.Channels).And.Contain(GlossaryScope.Groups);
    }

    [Fact]
    public void Build_FindsAMetricByName_IgnoringCase_AndDropsSectionsWithoutAMatch()
    {
        // Act
        var sections = GlossaryView.Build(GlossaryScope.All, " gini ", Defaults);

        // Assert
        sections.Select(section => section.Title).Should().Equal("Groups only", "Global statistics");
        sections.SelectMany(section => section.Rows).Select(row => row.Entry.Key)
            .Should().Equal(MetricKey.ContributionConcentration, MetricKey.AttentionConcentration);
    }

    [Fact]
    public void Build_FindsAMetricByItsMeaning() =>
        GlossaryView.Build(GlossaryScope.PrivateChats, "long pause", Defaults)
            .SelectMany(section => section.Rows).Select(row => row.Entry.Key)
            .Should().Equal(MetricKey.Session);

    [Fact]
    public void Build_ShowsNothing_WhenNoMetricMatches() =>
        GlossaryView.Build(GlossaryScope.All, "no such metric", Defaults).Should().BeEmpty();

    [Fact]
    public void Rows_CarryTheThresholdsOfTheGivenSettings()
    {
        // Arrange
        var context = MetricHelpContext.Of(new StatisticsSettings { SessionPauseMinutes = 90 });

        // Act
        var rows = GlossaryView.Build(GlossaryScope.PrivateChats, search: null, context).Single().Rows;

        // Assert
        var session = rows.Single(row => row.Entry.Key == MetricKey.Session);
        session.Threshold.Should().Be("1 h 30 min");
        session.SettingsHref.Should().Be(AppRoutes.StatisticsSettings);
        session.Explanation.Should().Contain("at least 1 h 30 min");

        var synchrony = rows.Single(row => row.Entry.Key == MetricKey.Synchrony);
        synchrony.Threshold.Should().BeNull();
        synchrony.SettingsHref.Should().BeNull();
    }

    [Fact]
    public void ParseScope_ReadsWhatQueryValueWrites_AndFallsBackToAll()
    {
        // Act & Assert
        GlossaryView.Scopes.Should().AllSatisfy(scope =>
            GlossaryView.ParseScope(GlossaryView.QueryValue(scope)).Should().Be(scope));
        GlossaryView.ParseScope("unknown").Should().Be(GlossaryScope.All);
        GlossaryView.ParseScope(null).Should().Be(GlossaryScope.All);
    }

    [Fact]
    public void GlossaryFor_OpensTheGlossaryOnTheScope() =>
        AppRoutes.GlossaryFor(GlossaryScope.Groups).Should().Be("/glossary?scope=groups");

    [Fact]
    public void AMetricBuiltOnEitherOfTwoKinds_StaysWhileTheSourceGivesOne()
    {
        // Act
        string[] Names(ProviderData told) => [.. GlossaryView.Build(GlossaryScope.All, search: null, Defaults, tells: kind => told.HasFlag(kind))
            .SelectMany(section => section.Rows).Select(row => row.Entry.Name)];

        // Assert
        Names(ProviderData.Reactions).Should().Contain(["Most influential", "Most efficient"]);
        Names(ProviderData.ReplyLinks).Should().Contain(["Most influential", "Most efficient"]);
        Names(ProviderData.Forwards).Should().NotContain(["Most influential", "Most efficient"]);
    }

    [Fact]
    public void ASource_IsNotToldOfMetricsItsDataCannotGive()
    {
        // Arrange
        const ProviderData Told = ProviderData.Forwards;

        // Act
        var names = GlossaryView.Build(GlossaryScope.All, search: null, Defaults, tells: kind => Told.HasFlag(kind))
            .SelectMany(section => section.Rows).Select(row => row.Entry.Name).ToList();

        // Assert
        names.Should().NotContain(
        [
            "Reply chain", "Duration coverage", "Community", "Unconnected members", "Betweenness", "Members reached", "Answered",
            "Engagement rate", "Comment rate", "Reach rate (recent)", "Reach rate (all-time)", "Most influential", "Most efficient",
        ]);
        names.Should().Contain(["Answered by the other person", "Star reactions"]);
    }

    [Fact]
    public void ASourceOfEveryKind_KeepsEveryMetric() =>
        GlossaryView.Build(GlossaryScope.All, search: null, Defaults, tells: _ => true).Sum(section => section.Rows.Count)
            .Should().Be(MetricHelp.Entries.Count);
}

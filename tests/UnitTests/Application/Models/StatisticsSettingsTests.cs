using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Reflection;
using System.Text.Json.Nodes;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class StatisticsSettingsTests
{
    private const string PartialClaim = """{"SessionPauseMinutes":15,"InitiativeGapHours":2}""";

    [Fact]
    public void SerializeThenParse_RoundTrips()
    {
        // Arrange & Act
        var settings = new StatisticsSettings
        {
            SessionPauseMinutes = 15,
            InitiativeGapHours = 2,
            MonologueMinLength = 4,
            MicroMessageMaxLength = 8,
            LongMessageMinLength = 150,
        };

        var roundTripped = StatisticsSettings.Parse(settings.Serialize());

        // Assert
        roundTripped.Should().Be(settings);
    }

    [Fact]
    public void Serialize_KeepsTheSettingsAlone_AndNothingDerivedFromThem()
    {
        // Act
        var stored = JsonNode.Parse(StatisticsSettings.Default.Serialize())!.AsObject().Select(field => field.Key);

        // Assert
        stored.Should().BeEquivalentTo(typeof(StatisticsSettings).GetProperties().Where(property => property.CanWrite).Select(property => property.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    public void Parse_MissingOrMalformed_ReturnsDefault(string json)
    {
        // Act & Assert
        StatisticsSettings.Parse(json).Should().Be(StatisticsSettings.Default);
    }

    [Fact]
    public void ToConfiguration_MapsFriendlyUnits()
    {
        // Arrange
        var settings = new StatisticsSettings
        {
            SessionPauseMinutes = 15,
            InitiativeGapHours = 2,
            MonologueMinLength = 4,
            MicroMessageMaxLength = 8,
            LongMessageMinLength = 150,
        };

        // Act
        var configuration = settings.ToConfiguration();

        // Assert
        configuration.SessionPauseThreshold.Should().Be(TimeSpan.FromMinutes(15));
        configuration.InitiativeGapThreshold.Should().Be(TimeSpan.FromHours(2));
        configuration.MonologueMinLength.Should().Be(4);
        configuration.MicroMessageMaxLength.Should().Be(8);
        configuration.LongMessageMinLength.Should().Be(150);
    }

    [Fact]
    public void ToConfiguration_ClampsNonPositiveValuesToMinimum()
    {
        // Arrange
        var settings = new StatisticsSettings
        {
            SessionPauseMinutes = 0,
            InitiativeGapHours = -3,
            MonologueMinLength = 0,
            MicroMessageMaxLength = -1,
            LongMessageMinLength = 0,
        };

        // Act
        var configuration = settings.ToConfiguration();

        // Assert
        configuration.SessionPauseThreshold.Should().Be(TimeSpan.FromMinutes(1));
        configuration.InitiativeGapThreshold.Should().Be(TimeSpan.FromHours(1));
        configuration.MonologueMinLength.Should().Be(1);
        configuration.MicroMessageMaxLength.Should().Be(1);
        configuration.LongMessageMinLength.Should().Be(1);
    }

    [Fact]
    public void TheLargestNumberInEveryField_StillGivesAWorkingConfiguration()
    {
        // Arrange
        var settings = new StatisticsSettings();
        foreach (var number in NumberFields)
            number.SetValue(settings, int.MaxValue);

        // Act
        var configuration = StatisticsSettings.Parse(settings.Serialize()).ToConfiguration();

        // Assert
        configuration.SessionPauseThreshold.Should().Be(TimeSpan.FromDays(7));
        configuration.InitiativeGapThreshold.Should().Be(TimeSpan.FromDays(365));
        configuration.RapidFireMaxIntraBurstGap.Should().Be(TimeSpan.FromHours(1));
        configuration.GetType().GetProperties()
            .Where(property => property.PropertyType == typeof(int))
            .Select(property => (property.Name, Value: (int)property.GetValue(configuration)!))
            .Should().OnlyContain(number => number.Value < int.MaxValue);
        settings.EffectiveCounterRefreshWindowDays.Should().Be(365);
        settings.EffectiveCounterRefreshMaxPosts.Should().Be(StatisticsSettings.MaxCounterRefreshPosts);
    }

    [Fact]
    public void TheBounds_LeaveEveryDefaultAsItIs()
    {
        // Act
        var configuration = StatisticsSettings.Default.ToConfiguration();

        // Assert
        configuration.Should().Be(new StatisticsConfiguration());
    }

    [Fact]
    public void Default_MirrorsDomainConstants()
    {
        // Arrange & Act
        var defaults = StatisticsSettings.Default;

        // Assert
        defaults.SessionPauseMinutes.Should().Be((int)StatisticsConstants.Sessions.DefaultPauseThreshold.TotalMinutes);
        defaults.InitiativeGapHours.Should().Be((int)StatisticsConstants.Initiative.DefaultGapThreshold.TotalHours);
        defaults.MonologueMinLength.Should().Be(StatisticsConstants.Monologue.DefaultMinLength);
        defaults.MicroMessageMaxLength.Should().Be(StatisticsConstants.Count.MicroMessageMaxLength);
        defaults.LongMessageMinLength.Should().Be(StatisticsConstants.Count.LongMessageMinLength);
    }

    [Fact]
    public void DayStartHour_DefaultsToTheDomainDefault_AndAnOlderClaimGetsItToo()
    {
        // Act & Assert
        StatisticsSettings.Default.DayStartHour.Should().Be(StatisticsConstants.Days.DefaultStartHour);
        StatisticsSettings.Default.ToConfiguration().DayBoundary.Should().Be(DayBoundary.Default);
        StatisticsSettings.Parse(PartialClaim).DayStartHour.Should().Be(StatisticsConstants.Days.DefaultStartHour);
    }

    [Fact]
    public void DayStartHour_RoundTrips_IntoTheDayBoundary()
    {
        // Arrange
        var settings = new StatisticsSettings { DayStartHour = 6 };

        // Act
        var roundTripped = StatisticsSettings.Parse(settings.Serialize());

        // Assert
        roundTripped.DayStartHour.Should().Be(6);
        roundTripped.ToConfiguration().DayBoundary.Should().Be(new DayBoundary(6));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(23, 23)]
    [InlineData(24, 23)]
    [InlineData(99, 23)]
    public void ToConfiguration_ClampsACorruptDayStartHour(int raw, int expected)
    {
        // Act & Assert
        new StatisticsSettings { DayStartHour = raw }.ToConfiguration().DayBoundary.StartHour.Should().Be(expected);
    }

    [Fact]
    public void GroupTopMembers_DefaultsToDefaultTopK()
    {
        // Act & Assert
        StatisticsSettings.Default.GroupTopMembers.Should().Be(GroupPresentationContext.DefaultTopK);
        StatisticsSettings.Default.EffectiveGroupTopMembers.Should().Be(GroupPresentationContext.DefaultTopK);
    }

    [Fact]
    public void Parse_ClaimWithoutGroupTopMembers_UsesDefault()
    {
        // Act & Assert
        StatisticsSettings.Parse(PartialClaim).GroupTopMembers.Should().Be(GroupPresentationContext.DefaultTopK);
    }

    [Theory]
    [InlineData(2, StatisticsSettings.MinGroupTopMembers)]
    [InlineData(0, StatisticsSettings.MinGroupTopMembers)]
    [InlineData(-5, StatisticsSettings.MinGroupTopMembers)]
    [InlineData(3, 3)]
    [InlineData(10, 10)]
    [InlineData(25, 25)]
    [InlineData(100, StatisticsSettings.MaxGroupTopMembers)]
    public void EffectiveGroupTopMembers_ClampsToRange(int raw, int expected)
    {
        // Act & Assert
        new StatisticsSettings { GroupTopMembers = raw }.EffectiveGroupTopMembers.Should().Be(expected);
    }

    [Fact]
    public void GroupTopMembers_RoundTrips()
    {
        // Arrange & Act
        var settings = new StatisticsSettings { GroupTopMembers = 7 };

        // Assert
        StatisticsSettings.Parse(settings.Serialize()).GroupTopMembers.Should().Be(7);
    }

    [Fact]
    public void ChannelKnobs_DefaultToDomainConstants()
    {
        // Arrange & Act
        var defaults = StatisticsSettings.Default;

        // Assert
        defaults.TopPostsCount.Should().Be(StatisticsConstants.Channel.DefaultTopPostsCount);
        defaults.ErrWindowPosts.Should().Be(StatisticsConstants.Channel.DefaultErrWindowPosts);
        defaults.MinViewsForRateMetrics.Should().Be(StatisticsConstants.Channel.DefaultMinViewsForRateMetrics);
    }

    [Fact]
    public void ToConfiguration_MapsChannelKnobs()
    {
        // Arrange
        var settings = new StatisticsSettings { TopPostsCount = 5, ErrWindowPosts = 20, MinViewsForRateMetrics = 50 };

        // Act
        var configuration = settings.ToConfiguration();

        // Assert
        configuration.TopPostsCount.Should().Be(5);
        configuration.ErrWindowPosts.Should().Be(20);
        configuration.MinViewsForRateMetrics.Should().Be(50);
    }

    [Fact]
    public void ToConfiguration_ClampsChannelKnobsToMinimum()
    {
        // Arrange
        var settings = new StatisticsSettings { TopPostsCount = 0, ErrWindowPosts = -5, MinViewsForRateMetrics = 0 };

        // Act
        var configuration = settings.ToConfiguration();

        // Assert
        configuration.TopPostsCount.Should().Be(1);
        configuration.ErrWindowPosts.Should().Be(1);
        configuration.MinViewsForRateMetrics.Should().Be(1);
    }

    [Fact]
    public void ChannelKnobs_RoundTrip()
    {
        // Arrange
        var settings = new StatisticsSettings { TopPostsCount = 7, ErrWindowPosts = 42, MinViewsForRateMetrics = 250 };

        // Act
        var roundTripped = StatisticsSettings.Parse(settings.Serialize());

        // Assert
        roundTripped.TopPostsCount.Should().Be(7);
        roundTripped.ErrWindowPosts.Should().Be(42);
        roundTripped.MinViewsForRateMetrics.Should().Be(250);
    }

    [Fact]
    public void GlobalKnobs_DefaultToTheirConstants()
    {
        // Arrange & Act
        var defaults = StatisticsSettings.Default;

        // Assert
        defaults.GlobalTopChats.Should().Be(GlobalPresentationContext.DefaultTopChats);
        defaults.EffectiveGlobalTopChats.Should().Be(GlobalPresentationContext.DefaultTopChats);
        defaults.GlobalExcludeBots.Should().BeTrue();
        defaults.GlobalMinMessagesPerChat.Should().Be(StatisticsConstants.Global.DefaultMinMessagesPerChat);
        defaults.EffectiveGlobalMinMessagesPerChat.Should().Be(StatisticsConstants.Global.DefaultMinMessagesPerChat);
        defaults.EffectiveGlobalMinMessagesPerLeague.Should().Be(StatisticsConstants.Global.DefaultMinMessagesPerLeague);
    }

    [Theory]
    [InlineData(2, StatisticsSettings.MinGlobalTopChats)]
    [InlineData(0, StatisticsSettings.MinGlobalTopChats)]
    [InlineData(-5, StatisticsSettings.MinGlobalTopChats)]
    [InlineData(3, 3)]
    [InlineData(10, 10)]
    [InlineData(25, 25)]
    [InlineData(100, StatisticsSettings.MaxGlobalTopChats)]
    public void EffectiveGlobalTopChats_ClampsToRange(int raw, int expected)
    {
        // Act & Assert
        new StatisticsSettings { GlobalTopChats = raw }.EffectiveGlobalTopChats.Should().Be(expected);
    }

    [Theory]
    [InlineData(-1, StatisticsSettings.MinGlobalMinMessagesPerChat)]
    [InlineData(0, 0)]
    [InlineData(10, 10)]
    [InlineData(1000, 1000)]
    [InlineData(5000, StatisticsSettings.MaxGlobalMinMessagesPerChat)]
    public void EffectiveGlobalMinMessagesPerChat_ClampsToRange(int raw, int expected)
    {
        // Act & Assert
        new StatisticsSettings { GlobalMinMessagesPerChat = raw }.EffectiveGlobalMinMessagesPerChat.Should().Be(expected);
    }

    [Theory]
    [InlineData(-1, StatisticsSettings.MinGlobalMinMessagesPerLeague)]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    [InlineData(5000, StatisticsSettings.MaxGlobalMinMessagesPerLeague)]
    public void EffectiveGlobalMinMessagesPerLeague_ClampsToRange(int raw, int expected)
    {
        // Act & Assert
        new StatisticsSettings { GlobalMinMessagesPerLeague = raw }.EffectiveGlobalMinMessagesPerLeague.Should().Be(expected);
    }

    [Fact]
    public void GlobalKnobs_RoundTrip()
    {
        // Arrange
        var settings = new StatisticsSettings { GlobalTopChats = 7, GlobalExcludeBots = false, GlobalMinMessagesPerChat = 25, GlobalMinMessagesPerLeague = 250 };

        // Act
        var roundTripped = StatisticsSettings.Parse(settings.Serialize());

        // Assert
        roundTripped.GlobalTopChats.Should().Be(7);
        roundTripped.GlobalExcludeBots.Should().BeFalse();
        roundTripped.GlobalMinMessagesPerChat.Should().Be(25);
        roundTripped.GlobalMinMessagesPerLeague.Should().Be(250);
    }

    // Leaking into the domain configuration would invalidate every cached per-dialog analysis on a knob change.
    [Fact]
    public void GlobalKnobs_DoNotAffectToConfiguration()
    {
        // Arrange & Act
        var tuned = new StatisticsSettings { GlobalTopChats = 3, GlobalExcludeBots = false, GlobalMinMessagesPerChat = 500, GlobalMinMessagesPerLeague = 900 };

        // Assert
        tuned.ToConfiguration().Should().Be(StatisticsSettings.Default.ToConfiguration());
    }

    [Fact]
    public void Parse_ClaimWithoutGlobalKnobs_UsesDefaults()
    {
        // Act
        var parsed = StatisticsSettings.Parse(PartialClaim);

        // Assert
        parsed.GlobalTopChats.Should().Be(GlobalPresentationContext.DefaultTopChats);
        parsed.GlobalExcludeBots.Should().BeTrue();
        parsed.GlobalMinMessagesPerChat.Should().Be(StatisticsConstants.Global.DefaultMinMessagesPerChat);
    }

    private static IEnumerable<PropertyInfo> NumberFields => typeof(StatisticsSettings).GetProperties()
        .Where(property => property.PropertyType == typeof(int) && property.CanWrite);
}

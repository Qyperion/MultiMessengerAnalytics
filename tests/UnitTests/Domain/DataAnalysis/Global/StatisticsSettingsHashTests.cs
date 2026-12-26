using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class StatisticsSettingsHashTests
{
    [Fact]
    public void EqualConfigurations_ProduceEqualHashes()
    {
        // Arrange & Act
        var first = new StatisticsConfiguration();
        var second = new StatisticsConfiguration();

        // Assert
        StatisticsSettingsHash.Compute(first).Should().Be(StatisticsSettingsHash.Compute(second));
    }

    [Fact]
    public void EveryKnobASummaryReads_ChangesTheHash()
    {
        // Arrange
        var baseline = new StatisticsConfiguration();
        string baselineHash = StatisticsSettingsHash.Compute(baseline);

        var mutations = new[]
        {
            baseline with { SessionPauseThreshold = baseline.SessionPauseThreshold + TimeSpan.FromMinutes(1) },
            baseline with { InitiativeGapThreshold = baseline.InitiativeGapThreshold + TimeSpan.FromMinutes(1) },
            baseline with { MicroMessageMaxLength = baseline.MicroMessageMaxLength + 1 },
            baseline with { LongMessageMinLength = baseline.LongMessageMinLength + 1 },
            baseline with { DayBoundary = new DayBoundary(baseline.DayBoundary.StartHour + 1) },
        };

        // One mutation per public knob: a new configuration property must be added here, keeping the hash honest.

        // Act
        int knobCount = typeof(StatisticsConfiguration).GetProperties().Count(property => property.Name is not (
            nameof(StatisticsConfiguration.KnownData) or nameof(StatisticsConfiguration.MediaTypes)
            or nameof(StatisticsConfiguration.TopPostsCount) or nameof(StatisticsConfiguration.ErrWindowPosts)
            or nameof(StatisticsConfiguration.MinViewsForRateMetrics)
            or nameof(StatisticsConfiguration.MonologueMinLength) or nameof(StatisticsConfiguration.RapidFireMaxIntraBurstGap)
            or nameof(StatisticsConfiguration.RapidFireMinBurstSize) or nameof(StatisticsConfiguration.RapidFireMaxMedianWordsPerMessage)));

        // Assert
        mutations.Length.Should().Be(knobCount);

        foreach (var mutation in mutations)
            StatisticsSettingsHash.Compute(mutation).Should().NotBe(baselineHash);
    }

    [Fact]
    public void AKnobOfChannelsAlone_LeavesTheHash_AsAChannelHasNoSummary()
    {
        // Arrange
        var baseline = new StatisticsConfiguration();

        // Act
        var hash = StatisticsSettingsHash.Compute(baseline with
        {
            TopPostsCount = baseline.TopPostsCount + 1,
            ErrWindowPosts = baseline.ErrWindowPosts + 1,
            MinViewsForRateMetrics = baseline.MinViewsForRateMetrics + 1,
        });

        // Assert
        hash.Should().Be(StatisticsSettingsHash.Compute(baseline));
    }

    [Theory]
    [InlineData(2, DialogKind.Private)]
    [InlineData(5, DialogKind.Group)]
    public void AKnobNoFigureOfASummaryReads_LeavesTheHash_AndTheSummary(int userCount, DialogKind kind)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(userCount, includeMentions: true, includeReactorIdentities: true);
        var baseline = new StatisticsConfiguration();
        var changed = baseline with
        {
            MonologueMinLength = 2,
            RapidFireMaxIntraBurstGap = TimeSpan.FromHours(1),
            RapidFireMinBurstSize = 2,
            RapidFireMaxMedianWordsPerMessage = 1_000,
        };

        // Act
        var summary = SummaryUnder(changed);

        // Assert
        StatisticsSettingsHash.Compute(changed).Should().Be(StatisticsSettingsHash.Compute(baseline));
        summary.Should().BeEquivalentTo(SummaryUnder(baseline), options => options.WithStrictOrdering());

        ChatSummary SummaryUnder(StatisticsConfiguration configuration) =>
            ChatSummaryBuilder.Summarize("chat", "Chat", messages, users, configuration, kind, "g1");
    }

    [Fact]
    public void TheMediaTypesOfTheSource_AreNoKnob()
    {
        // Arrange
        var baseline = new StatisticsConfiguration();

        // Act
        var hash = StatisticsSettingsHash.Compute(baseline with { MediaTypes = MediaTypeSet.Of([MediaType.SharedReel]) });

        // Assert
        hash.Should().Be(StatisticsSettingsHash.Compute(baseline));
    }

    [Theory]
    [InlineData(SourceData.None)]
    [InlineData(SourceData.ReplyLinks | SourceData.Edits)]
    public void WhatTheSourceTells_IsNoKnob_SoSummariesStoredBeforeItStayCurrent(SourceData knownData)
    {
        // Arrange
        var baseline = new StatisticsConfiguration();

        // Act
        var hash = StatisticsSettingsHash.Compute(baseline with { KnownData = knownData });

        // Assert
        hash.Should().Be(StatisticsSettingsHash.Compute(baseline));
    }

    [Fact]
    public void EveryMemberTheSourceSets_IsNoKnob()
    {
        // Arrange
        var baseline = new StatisticsConfiguration();
        var underAnotherSource = baseline.WithSource(SourceData.ReplyLinks, MediaTypeSet.Of([MediaType.SharedReel]));
        int sourceMembers = typeof(StatisticsConfiguration).GetMethods()
            .Single(method => method.Name == nameof(StatisticsConfiguration.WithSource))
            .GetParameters().Length;
        int changedMembers = typeof(StatisticsConfiguration).GetProperties()
            .Count(property => !Equals(property.GetValue(underAnotherSource), property.GetValue(baseline)));

        // Act
        var hash = StatisticsSettingsHash.Compute(underAnotherSource);

        // Assert
        changedMembers.Should().Be(sourceMembers, "every member of the source must leave its default here");
        hash.Should().Be(StatisticsSettingsHash.Compute(baseline));
    }

    [Fact]
    public void Hash_IsStableAcrossCalls()
    {
        // Arrange & Act
        var configuration = new StatisticsConfiguration { LongMessageMinLength = 7 };

        // Assert
        StatisticsSettingsHash.Compute(configuration)
            .Should().Be(StatisticsSettingsHash.Compute(configuration))
            .And.HaveLength(16);
    }
}

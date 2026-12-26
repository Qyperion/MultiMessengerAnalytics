using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class UnknownCallsTests
{
    private static readonly ProviderData AllButCalls = ProviderSets.AllData & ~ProviderData.Calls;
    private static readonly SourceData NoCalls = SourceData.All & ~SourceData.Calls;

    private static IEnumerable<string> VisibleTabKeys(DialogAnalysisResult statistics)
    {
        static IEnumerable<StatTabDefinition> Flatten(IEnumerable<StatTabDefinition> tabs) =>
            tabs.SelectMany(tab => Flatten(tab.Children).Prepend(tab));

        return Flatten(DialogStatTabs.VisibleFor(statistics, ownerUserId: null, showDebug: false)).Select(tab => tab.Key);
    }

    [Fact]
    public void TheCallsTab_IsOfferedOnlyWhenTheSourceHasCalls()
    {
        // Arrange
        var statistics = Analyses.Private();

        // Act & Assert
        VisibleTabKeys(statistics).Should().Contain(DialogStatTabKeys.CallsTabKey);
        VisibleTabKeys(statistics.ToldOnly(AllButCalls)).Should().NotContain(DialogStatTabKeys.CallsTabKey);
    }

    [Fact]
    public void APrivateChatsOverview_NamesTheCallsItsTabsLack()
    {
        // Act & Assert
        new OverviewProbe(Analyses.Private().ToldOnly(AllButCalls)).Note.Should().Be(ProviderSets.NoteFor(ProviderData.Calls));
        new OverviewProbe(Analyses.Group(6).ToldOnly(AllButCalls)).Note.Should().BeNull("a group offers its calls only when it has some");
    }

    [Fact]
    public void APairOfGroupMembers_NamesNoTabItsPageDoesNotOffer()
    {
        // Arrange
        var pair = new OverviewProbe(Analyses.Private().ToldOnly(AllButCalls & ~ProviderData.Reactions & ~ProviderData.Edits))
        {
            IsPairOfGroupMembers = true,
        };

        // Act & Assert
        pair.Note.Should().BeNull();
    }

    [Fact]
    public void WithoutCalls_WhatRefinesThemIsNotNamedApart()
    {
        // Act
        var note = MissingDataNotes.For(
            ProviderData.Calls | ProviderData.CallKinds | ProviderData.DeclinedCalls | ProviderData.CallDurations, profile: null);

        // Assert
        note.Should().Be(MissingDataNotes.For(ProviderData.Calls, profile: null));
    }

    [Fact]
    public void Global_LeavesCallsOut_WithoutThem()
    {
        // Arrange
        ChatSummary[] chats = [Summaries.Chat("chat", 100)];

        // Act
        var told = new GlobalMeVsPartnersView(new GlobalAnalysisResult(chats), DialogKind.Private, new StatisticsConfiguration());
        var left = new GlobalMeVsPartnersView(
            new GlobalAnalysisResult(chats, knownData: NoCalls), DialogKind.Private, new StatisticsConfiguration());

        // Assert
        told.Rows.Select(row => row.Key).Should().Contain("calls");
        left.Rows.Select(row => row.Key).Should().NotContain("calls");
        ChatTableColumns.OfferedIn(isGroup: false, NoCalls).Select(column => column.Key).Should().NotContain(ChatTableColumns.Calls);
        GlobalChatsView.RankMetricsFor(isGroup: false, NoCalls).Select(metric => metric.Key).Should().NotContain("calls");
    }

    private sealed class OverviewProbe : CountStatisticsTabComponent
    {
        public OverviewProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public string? Note => LeftOutNote;
    }
}

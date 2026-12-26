using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class WeighGlobalDownloadsStepTests
{
    [Fact]
    public async Task RunAsync_ProviderThatDownloads_GivesTheRunATimeLeft()
    {
        // Arrange
        var (run, cache) = RunOver(new FakeDataProvider());

        // Act
        await new WeighGlobalDownloadsStep { Run = run }.RunAsync(new FakeStepExecutionContext(run.AppState));

        // Assert
        run.Progress.EstimatedTimeLeft.Should().NotBeNull();
        cache.TryGetCalls.Should().BePositive();
    }

    [Fact]
    public async Task RunAsync_MessagesAlreadyOnThisComputer_ForecastsNoWaitAndReadsNothing()
    {
        // Arrange
        var (run, cache) = RunOver(new FakeDataProvider { Capabilities = ProviderCapabilities.None });

        // Act
        await new WeighGlobalDownloadsStep { Run = run }.RunAsync(new FakeStepExecutionContext(run.AppState));

        // Assert
        run.Progress.EstimatedTimeLeft.Should().BeNull();
        run.Progress.ApproxDownloadedMessagesPerMinute.Should().BeNull();
        cache.TryGetCalls.Should().Be(0);
    }

    private static (GlobalLoadingRun Run, FakeCacheService Cache) RunOver(FakeDataProvider provider)
    {
        var cache = new FakeCacheService();
        var appState = WorkflowTestFactory.State(provider, cache);
        var dialog = WorkflowTestFactory.Dialog("dialog-1", messagesCount: 5_000);
        dialog.LastMessageId = "5000";
        appState.Dialogs = [dialog];
        var selection = new GlobalChatSelection { Kind = ConversationKind.Private, Id = "dialog-1" };
        var run = new GlobalLoadingRun
        {
            AppState = appState,
            SummaryStore = new GlobalSummaryStore(() => cache),
            Selections = [selection],
            Progress = new GlobalLoadingProgress([new GlobalRunChat { Selection = selection, Name = "Pat", PeopleMessagesCount = 5_000 }]),
        };
        return (run, cache);
    }
}

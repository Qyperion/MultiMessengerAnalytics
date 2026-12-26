using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportLoadingTests
{
    private const int MessagesCount = 250;

    private static async Task<(TelegramExportDataProvider Provider, ScopedAppState AppState)> SignedInAsync(string chat)
    {
        var provider = await FileImports.ImportedAsync(
            await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache())),
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(TelegramExportJson.Full(chat)) });

        var conversations = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        var appState = new ScopedAppState
        {
            Services = { DataProvider = provider, CacheService = new FakeCacheService() },
            SessionId = "session-export",
            User = await provider.GetUserInfo(TestContext.Current.CancellationToken),
            Dialogs = [.. conversations.Dialogs],
            Chats = [.. conversations.Chats],
            Channels = [.. conversations.Channels],
        };
        return (provider, appState);
    }

    private static async Task LoadAsync(ScopedAppState appState, ConversationDescriptor conversation)
    {
        using var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>());
        var workflowId = await host.Host.StartWorkflow(
            DialogLoadingWorkflow.WorkflowId,
            new DialogLoadingRun { AppState = appState, Conversation = conversation });
        await host.PublishWhenAwaitedAsync(nameof(MainDashboardWorkflow), appState.CircuitId, appState.CircuitId);
        await host.WaitForCompletionAsync(workflowId);

        host.StepErrors.Should().BeEmpty();
    }

    private static IEnumerable<(string Id, string Text)> MessagesOfTheFile() =>
        Enumerable.Range(1, MessagesCount).Select(id =>
            (id.ToString(CultureInfo.InvariantCulture), string.Create(CultureInfo.InvariantCulture, $"message {id}")));

    [Fact]
    public async Task DialogLoading_OfAnImportedPrivateChat_LoadsEveryMessageOfTheFile()
    {
        // Arrange
        var (_, appState) = await SignedInAsync(
            TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(MessagesCount)));
        var conversation = appState.AllConversations.Single();

        // Act
        await LoadAsync(appState, conversation);

        // Assert
        appState.Residency.GetStatistics(conversation.ResidencyKey)!.Messages
            .Select(message => (message.MessageId, message.Text ?? string.Empty))
            .Should().BeEquivalentTo(MessagesOfTheFile());
    }

    [Fact]
    public async Task DialogLoading_OfAnImportedGroup_LoadsEveryMessageAndThoseWhoWrote()
    {
        // Arrange
        var (_, appState) = await SignedInAsync(
            TelegramExportJson.Chat("private_group", 3003, "Team", TelegramExportJson.Messages(MessagesCount)));
        var conversation = appState.AllConversations.Single();

        // Act
        await LoadAsync(appState, conversation);

        // Assert
        appState.Residency.GetStatistics(conversation.ResidencyKey)!.Messages
            .Select(message => (message.MessageId, message.Text ?? string.Empty))
            .Should().BeEquivalentTo(MessagesOfTheFile());
        (appState.Residency.GetChatRoster(conversation.ResidencyKey)?.Users.Select(user => user.Id.Id))
            .Should().Equal("1001", "2002");
    }
}

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal static class WorkflowTestFactory
{
    public static readonly DateTime BaseDate = new(2026, 5, 13, 10, 0, 0, DateTimeKind.Utc);

    public static ScopedAppState State(FakeDataProvider provider, FakeCacheService? cache = null, UserSettings settings = UserSettings.None) => new()
    {
        Services =
        {
            DataProvider = provider,
            CacheService = cache ?? new FakeCacheService(),
        },
        Settings = settings,
    };

    public static DtoUser User(string id = "user-1", string accessHash = "hash-1") => new()
    {
        Id = id,
        FirstName = id,
        AccessHash = accessHash,
    };

    public static DtoDialog Dialog(string id = "dialog-1", DtoUser? recipient = null, int? messagesCount = null) => new()
    {
        Id = id,
        LastMessageId = "last-" + id,
        Recipient = recipient ?? User(id + "-user", "hash-" + id),
        MessagesCount = messagesCount,
    };

    public static DtoChat Chat(string id = "chat-1", string? title = null, int membersCount = 0, int? messagesCount = null) => new()
    {
        Id = id,
        Title = title ?? id,
        MembersCount = membersCount,
        MessagesCount = messagesCount,
    };

    public static DtoChannel Channel(string id = "channel-1", string accessHash = "hash-1", string? title = null, int subscribersCount = 0, int? messagesCount = null) => new()
    {
        Id = id,
        AccessHash = accessHash,
        Title = title ?? id,
        SubscribersCount = subscribersCount,
        MessagesCount = messagesCount,
    };

    public static DtoMessage Message(string id = "message-1") => new()
    {
        MessageId = id,
        FromId = "user-1",
        Date = BaseDate,
        Text = "hello",
    };

    public static DtoMessage NumberedMessage(string peerUserId, int id) => new()
    {
        MessageId = id.ToString(CultureInfo.InvariantCulture),
        FromId = id % 2 == 0 ? "user-1" : peerUserId,
        Date = BaseDate.AddMinutes(id),
        Text = string.Create(CultureInfo.InvariantCulture, $"hello {id}"),
        // The domain mapping treats Media as always-present (providers set it on every message).
        Media = new DtoMedia(),
    };

    public static void ServeMessages(FakeDataProvider provider, ScopedAppState appState, Dictionary<string, int> countsByConversationId)
    {
        int CountOf(string peerId)
        {
            var conversation = appState.AllConversations.First(c => c.InputPeer.Id == peerId);
            return countsByConversationId[conversation.Id.Id];
        }

        provider.LastMessageContainerHandler = (inputPeer, _) =>
        {
            var count = CountOf(inputPeer.Id!);
            return Task.FromResult(new DtoMessagesContainer
            {
                Count = count,
                Messages = count > 0 ? [NumberedMessage("?", count)] : [],
            });
        };

        provider.RequestedMessagesHandler = (parameters, _) =>
        {
            var conversation = appState.AllConversations.First(c => c.InputPeer.Id == parameters.InputPeer.Id);
            var total = countsByConversationId[conversation.Id.Id];
            var start = (parameters.MinMessageId is null ? 0 : int.Parse(parameters.MinMessageId, CultureInfo.InvariantCulture)) + parameters.Offset + 1;
            var count = Math.Clamp(total - start + 1, 0, DialogLoadingWorkflow.MessageChunkSize);
            IReadOnlyCollection<DtoMessage> page = Enumerable.Range(start, count)
                .Select(id => NumberedMessage(conversation.Recipient?.Id ?? "member-1", id))
                .ToArray();
            return Task.FromResult(page);
        };
    }

    /// <summary>A failure after which every later call would fail the same way: a wait too long to sit out, or the end of
    /// the session.</summary>
    public static Exception LastingFailure(bool sessionEnded) => sessionEnded
        ? new ProviderSessionEndedException("Messenger", new InvalidOperationException("AUTH_KEY_UNREGISTERED"))
        : new ProviderThrottledException("Messenger", TimeSpan.FromHours(1), new InvalidOperationException("FLOOD_WAIT_3600"));

    public static void AddDialogs(ScopedAppState appState, int count)
    {
        for (var i = 0; i < count; i++)
            appState.DialogScoutingQueue.AddLast(Dialog(string.Create(CultureInfo.InvariantCulture, $"dialog-{i}")));
    }

    /// <summary>Leaves the state a finished load does, with no analysis behind it.</summary>
    public static void RegisterLoadedDialog(ScopedAppState appState, DialogId dialogId, LoadedCursor cursor = default)
    {
        appState.Residency.MarkLoadStarted(dialogId);
        appState.Residency.MarkMessagesAssembled(dialogId);
        appState.Residency.PublishStatistics(dialogId, null!);
        appState.Residency.RegisterLoadedDialogAndEvict(dialogId, cursor);
    }

    public static CalculateStatisticsStep AnalysisStep(
        ScopedAppState appState, ConversationDescriptor conversation, IReadOnlyCollection<Message> messages,
        GroupPeople? people = null, SharedAnalyses? shared = null) => new(shared: shared)
        {
            Run = new DialogLoadingRun
            {
                AppState = appState,
                Conversation = conversation,
                Messages = messages,
                People = people ?? GroupPeople.None,
            },
        };

    public static TheoryData<byte[]> EmptyPhotoPayloads() =>
    [
        null!,
        Array.Empty<byte>(),
    ];
}

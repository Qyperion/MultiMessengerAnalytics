using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class MyConversationsStep(TimeProvider? clock = null) : ProviderStep, ICacheableStepBody
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    // Defaulted to empty so a no-op step never writes null into AppState via Output binding.
    public DtoChat[] Chats { get; set; } = [];
    public DtoDialog[] Dialogs { get; set; } = [];
    public DtoChannel[] Channels { get; set; } = [];
    public DateTime? FetchedAtUtc { get; set; }

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        var conversations = await WorkflowRetryHelper.RequiredAsync(
            token => provider.GetUserConversations(token),
            nameof(MyConversationsStep),
            context.CancellationToken).ConfigureAwait(false);
        SetLists(FetchedConversations.Of(conversations));
        FetchedAtUtc = _clock.GetUtcNow().UtcDateTime;
        return ExecutionResult.Next();
    }

    public bool ShouldBeCached() => AppState.Caches(UserSettings.CacheConversationsList);
    public string GetStoreName() => CacheConstants.ConversationsListStoreName;
    // RefreshConversationsStep overwrites the same entry.
    public string GetStepName() => CacheConstants.ConversationsListEntryId;

    public object GetStepResult() => new FetchedConversations(Dialogs, Chats, Channels).ToCacheRecord(FetchedAtUtc);

    public void SetStepResult(object result)
    {
        var conversations = result as DtoUserConversations;
        SetLists(FetchedConversations.Of(conversations));
        FetchedAtUtc = conversations?.FetchedAtUtc;
    }

    private void SetLists(FetchedConversations lists) => (Dialogs, Chats, Channels) = lists;
}

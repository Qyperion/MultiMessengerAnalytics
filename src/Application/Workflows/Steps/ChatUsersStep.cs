using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Not cached: the roster is fetched again on every load.</summary>
public class ChatUsersStep : ProviderStep
{
    public ConversationDescriptor Conversation { get; set; } = default!;

    public GroupPeople People { get; private set; } = GroupPeople.None;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        if (Conversation.Kind != ConversationKind.Group)
            return ExecutionResult.Next();

        var roster = await WorkflowRetryHelper.RequiredAsync(
            token => provider.GetChatRoster(Conversation.InputPeer, token),
            $"{nameof(ChatUsersStep)}:{Conversation.Id}",
            context.CancellationToken).ConfigureAwait(false);

        People = new GroupPeople(roster ?? new DtoChatRoster(), []);
        return ExecutionResult.Next();
    }
}

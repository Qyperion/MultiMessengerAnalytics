using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class GenerateUserAvatarStep(IAvatarGenerator avatarGenerator) : StepBody
{
    public DtoUser? User { get; set; }

    public override ExecutionResult Run(IStepExecutionContext context)
    {
        // Null for a group, which has no recipient; the page shows its group placeholder.
        if (User is not { } user)
            return ExecutionResult.Next();

        user.SetPhoto(avatarGenerator.GenerateAvatar(user));
        return ExecutionResult.Next();
    }
}

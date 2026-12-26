using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class MyUserInfoStep : ProviderStep, ICacheableStepBody
{
    public DtoUser User { get; set; } = default!;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        User = await WorkflowRetryHelper.RequiredAsync(
            token => provider.GetUserInfo(token),
            nameof(MyUserInfoStep),
            context.CancellationToken).ConfigureAwait(false);
        return ExecutionResult.Next();
    }

    public bool ShouldBeCached() => AppState.Caches(UserSettings.CacheBasicUserInfo);
    public string GetStoreName() => CacheConstants.BasicUserInfoStoreName;
    public string GetStepName() => CacheConstants.BasicUserInfoEntryId;
    public object GetStepResult() => User;
    public void SetStepResult(object result) => User = (DtoUser)result;
}

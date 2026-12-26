using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;
using WorkflowCore.Models;
using WorkflowCore.Primitives;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>The refresh runs as an inline step, which needs no DI registration.</summary>
public static class WorkflowBuilderExtensions
{
    extension<TData, TStep>(IStepBuilder<TData, TStep> builder)
        where TData : IAppStateData
        where TStep : IStepBody, IAppStateStep
    {
        public IStepBuilder<TData, TStep> WithAppState() => builder.Input(step => step.AppState, data => data.AppState);
    }

    extension<TData, TStep>(IStepBuilder<TData, TStep> builder)
        where TData : IAppStateData
        where TStep : IStepBody
    {
        public IStepBuilder<TData, InlineStepBody> ThenRefresh(StateTopic topic) => builder.Then(context =>
        {
            ((TData)context.Workflow.Data).AppState.Notifier.StateHasChangedSafe(topic);
            return ExecutionResult.Next();
        });
    }
}

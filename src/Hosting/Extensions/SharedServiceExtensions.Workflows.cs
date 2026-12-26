using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

using WorkflowCore.Interface;
using WorkflowCore.Models;
using WorkflowCore.Models.LifeCycleEvents;
using WorkflowCore.Services;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static partial class SharedServiceExtensions
{
    // Memory persistence never drops a finished instance, so it is purged here, but not at once: a just-finished one
    // is still read (RunChatWorkflowStep polls its child, WorkflowCore saves it after the last step). Not for long: it
    // holds its circuit's state, the chats of a tab closed since among it.
    private static readonly TimeSpan FinishedWorkflowRetention = TimeSpan.FromMinutes(1);

    extension(IServiceCollection services)
    {
        private IServiceCollection AddWorkflows()
        {
            services.AddWorkflow();
            services.AddWorkflowMiddleware<WorkflowLoggingPreMiddleware>();
            services.AddWorkflowMiddleware<WorkflowLoggingPostMiddleware>();
            services.AddWorkflowStepMiddleware<WorkflowStepLoggingMiddleware>();
            // Order is nesting order (first = outermost), so a failing cache read is captured as the reason too.
            services.AddWorkflowStepMiddleware<WorkflowFailureReasonMiddleware>();
            services.AddWorkflowStepMiddleware<WorkflowStepCachingMiddleware>();

            return services
                .AddSingleton<IAvatarGenerator, AvatarGenerator>()
                .AddWorkflowSteps();
        }

        // Step bodies with constructor-injected dependencies must be registered here: WorkflowCore never builds an
        // unregistered one, and its step silently retries forever.
        public IServiceCollection AddWorkflowSteps()
        {
            return services
                .AddTransient<PeopleOutsideRosterStep>()
                .AddTransient<BatchDialogScoutingStep>()
                .AddTransient<BatchGroupScoutingStep>()
                .AddTransient<BatchChannelScoutingStep>()
                .AddTransient<BeginGlobalChatStep>()
                .AddTransient<CalculateStatisticsStep>()
                .AddTransient<ChatUsersStep>()
                .AddTransient<ComputeExpectedChunksStep>()
                .AddTransient<DownloadNewMessagesStep>()
                .AddTransient<FetchReactionIdentitiesStep>()
                .AddTransient<GenerateUserAvatarStep>()
                .AddTransient<MessageCountStep>()
                .AddTransient<MyConversationsStep>()
                .AddTransient<MyUserInfoStep>()
                .AddTransient<PublishEventStep>()
                .AddTransient<QueueDialogScoutingStep>()
                .AddTransient<RefreshConversationsStep>()
                .AddTransient<RefreshPostCountersStep>()
                .AddTransient<RememberAccountStep>()
                .AddTransient<RunChatWorkflowStep>()
                .AddTransient<SaveMessagesManifestStep>()
                .AddTransient<SummarizeChatStep>()
                .AddTransient<UserMessagesStep>()
                .AddTransient<UserPhotoStep>()
                .AddTransient<WeighGlobalDownloadsStep>();
        }
    }

    extension(IServiceProvider serviceProvider)
    {
        public void StartSharedWorkflowHost()
        {
            var host = serviceProvider.GetRequiredService<IWorkflowHost>();
            host.RegisterWorkflow<MainDashboardWorkflow, ScopedAppState>();
            host.RegisterWorkflow<DialogListWorkflow, ScopedAppState>();
            host.RegisterWorkflow<GroupListWorkflow, ScopedAppState>();
            host.RegisterWorkflow<ChannelListWorkflow, ScopedAppState>();
            host.RegisterWorkflow<ConversationsRefreshWorkflow, ScopedAppState>();
            host.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>();
            host.RegisterWorkflow<GlobalLoadingWorkflow, GlobalLoadingRun>();
            host.RegisterWorkflow<GlobalChatWorkflow, GlobalLoadingRun>();

            var executionLog = serviceProvider.GetRequiredService<IWorkflowExecutionLog>();
            var purger = (IWorkflowPurger)serviceProvider.GetRequiredService<ISingletonMemoryProvider>();
            host.OnLifeCycleEvent += lifeCycleEvent =>
            {
                RecordTerminated(executionLog, lifeCycleEvent);
                if (lifeCycleEvent is WorkflowCompleted or WorkflowTerminated)
                    PurgeFinishedWorkflows(purger, DateTime.UtcNow - FinishedWorkflowRetention);
            };

            host.Start();
        }
    }

    // The post-workflow middleware runs only for a workflow that completes, never for one its step's error ended; the
    // step middleware has already given the log that error.
    internal static void RecordTerminated(IWorkflowExecutionLog executionLog, LifeCycleEvent lifeCycleEvent)
    {
        if (lifeCycleEvent is WorkflowTerminated run)
            executionLog.RecordCompleted(run.WorkflowInstanceId, run.WorkflowDefinitionId, run.Version, success: false);
    }

    internal static void PurgeFinishedWorkflows(IWorkflowPurger purger, DateTime finishedBeforeUtc)
    {
        purger.PurgeWorkflows(WorkflowStatus.Complete, finishedBeforeUtc).GetAwaiter().GetResult();
        purger.PurgeWorkflows(WorkflowStatus.Terminated, finishedBeforeUtc).GetAwaiter().GetResult();
    }
}

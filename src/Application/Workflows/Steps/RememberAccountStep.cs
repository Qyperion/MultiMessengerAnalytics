using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

// WorkflowCore builds a step outside the circuit's scope, so the step takes the store every circuit shares rather than a
// circuit's session manager.
public class RememberAccountStep(ISessionStore sessions) : StepBody, IAppStateStep
{
    public ScopedAppState AppState { get; set; } = default!;

    public DtoUser? User { get; set; }

    public override ExecutionResult Run(IStepExecutionContext context)
    {
        if (User is not { } user || AppState.SessionId is not { Length: > 0 } sessionId)
            return ExecutionResult.Next();

        try
        {
            // A photo that failed to download keeps the one saved before; only an account without a photo clears it.
            if (user.Photo is null)
                SavePhoto(sessionId, null);
            else if (user.Photo.PhotoSrc is { Length: > 0 } photoSrc)
                SavePhoto(sessionId, photoSrc);
        }
        catch (Exception ex)
        {
            // Every chat's load waits for the steps after this one, and none waits on the picture of a saved account.
            Log.Warning(ex, "Saving the photo of the account of session {SessionId} failed", sessionId);
        }

        return ExecutionResult.Next();
    }

    private void SavePhoto(string sessionId, string? photoSrc)
    {
        if (sessions.Get(sessionId) is not { } session || session.PhotoSrc == photoSrc)
            return;

        session.PhotoSrc = photoSrc;
        sessions.Upsert(session);
    }
}

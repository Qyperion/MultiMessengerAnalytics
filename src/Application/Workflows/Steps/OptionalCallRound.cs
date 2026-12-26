using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>The optional calls one pass of a step makes. After a wait too long to sit out, the end of the session or a stop
/// by the user, every later call would fail the same way, so <see cref="WorkflowRetryHelper"/> answers the rest of the round
/// with nothing, without asking. One round serves calls made in parallel.</summary>
/// <param name="endsWhenTriesRunOut">For a step a page waits for: a call that ran out of its tries ends the round too, as
/// every one after it would wait as long again.</param>
public sealed class OptionalCallRound(bool endsWhenTriesRunOut = false)
{
    private volatile bool _hasEnded;

    public bool HasEnded => _hasEnded;

    internal void Note(Exception failure)
    {
        if (failure is ThrottleWaitTooLongException or ProviderSessionEndedException or LoadStoppedException
            || (endsWhenTriesRunOut && WorkflowRetryHelper.IsTransient(failure)))
            _hasEnded = true;
    }
}

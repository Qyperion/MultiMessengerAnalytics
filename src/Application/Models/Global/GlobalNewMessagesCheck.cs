namespace MultiMessengerAnalytics.Application.Models.Global;

public enum NewMessagesCheckState
{
    NotChecked,
    Checking,
    UpToDate,
    FoundNewMessages,

    /// <summary>A scout or another refresh still iterates the chat list, so this one did not start.</summary>
    Refused,
    Failed,
}

/// <summary>The picker's check for new messages: a chat-list refresh, then its plan read again. A run classifies each
/// chat from the list alone, so messages newer than the list show only after a refresh.</summary>
public sealed class GlobalNewMessagesCheck
{
    private DateTime? _listFetchedBeforeUtc;

    public NewMessagesCheckState State { get; private set; }

    public bool IsChecking => State == NewMessagesCheckState.Checking;

    public void Begin(DateTime? listFetchedAtUtc)
    {
        _listFetchedBeforeUtc = listFetchedAtUtc;
        State = NewMessagesCheckState.Checking;
    }

    public void Refuse() => State = NewMessagesCheckState.Refused;

    public void Fail() => State = NewMessagesCheckState.Failed;

    /// <summary>A failed refresh keeps the old list and its fetch moment, which is the only trace it leaves.</summary>
    public void Complete(DateTime? listFetchedAtUtc, GlobalRunPlan plan)
    {
        if (!IsChecking)
            return;

        if (listFetchedAtUtc is null || listFetchedAtUtc == _listFetchedBeforeUtc)
            State = NewMessagesCheckState.Failed;
        else
            State = plan.HasWork ? NewMessagesCheckState.FoundNewMessages : NewMessagesCheckState.UpToDate;
    }

    /// <summary>A verdict speaks of the selection it was reached for.</summary>
    public void Reset()
    {
        if (!IsChecking)
            State = NewMessagesCheckState.NotChecked;
    }
}

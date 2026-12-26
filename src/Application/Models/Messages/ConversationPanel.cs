namespace MultiMessengerAnalytics.Application.Models.Messages;

/// <summary>Blazor reuses a tab across chats and periods, so the panel closes on a new analysis.</summary>
public sealed class ConversationPanel
{
    // An object, since a channel tab shows a channel analysis.
    private object? _analysis;

    public ConversationTarget? Target { get; private set; }

    public void Show(ConversationTarget target) => Target = target;

    public void Close() => Target = null;

    public bool CloseIfOpen()
    {
        if (Target is null)
            return false;

        Close();
        return true;
    }

    public void CloseOnScopeChange(object analysis)
    {
        if (ReferenceEquals(_analysis, analysis))
            return;

        _analysis = analysis;
        Close();
    }
}

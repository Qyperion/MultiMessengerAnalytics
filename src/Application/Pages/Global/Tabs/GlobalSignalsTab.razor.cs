using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalSignalsTabComponent : GlobalTabBase
{
    private static readonly IReadOnlySet<string> NoChats = new HashSet<string>();

    [Parameter] public IReadOnlySet<string> NewMessagesChatKeys { get; set; } = NoChats;

    /// <summary>Null while the list loads.</summary>
    [Parameter] public DateTime? ChatListDay { get; set; }

    [Parameter] public EventCallback RefreshChatList { get; set; }

    private IReadOnlySet<string> _nonHumanChatKeys = NoChats;
    private IReadOnlySet<string> _newMessagesChatKeys = NoChats;
    private DateTime? _chatListDay;

    protected GlobalSignalsView SignalsView =>
        GetOrCompute(nameof(SignalsView), () => new GlobalSignalsView(
            Result, _chatListDay, _nonHumanChatKeys, _newMessagesChatKeys, AppState.Services.Has(ProviderCapabilities.LiveUpdates)));

    // The list and the freshness verdict change under an unchanged Result, and the signals are memoized per Result.
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var nonHumanChatKeys = NonHumanChatKeys;
        if (_nonHumanChatKeys.SetEquals(nonHumanChatKeys)
            && _newMessagesChatKeys.SetEquals(NewMessagesChatKeys)
            && _chatListDay == ChatListDay)
        {
            return;
        }

        _nonHumanChatKeys = nonHumanChatKeys;
        _newMessagesChatKeys = NewMessagesChatKeys;
        _chatListDay = ChatListDay;
        DropDerivedValues();
    }

    protected string NoSignalsDescription => SignalWriter.NoSignals(SignalsView.AsOf, SignalsView.IsChatListBehind);

    protected bool IsRefreshingChatList => AppState.IsRefreshingConversations;

    /// <summary>The refresh replaces the arrays every scout iterates, so it waits for them all.</summary>
    protected bool IsChatListRefreshBlocked => AppState.IsAnyScoutingInProgress;
}

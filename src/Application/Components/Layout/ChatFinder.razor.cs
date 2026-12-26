using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Components.Layout;

public class ChatFinderComponent : AppStateComponent, IAsyncDisposable
{
    private const string FactSeparator = " · ";

    protected override StateTopic SubscribedTopics => StateTopic.Session | StateTopic.DialogsList | StateTopic.Scouting;

    protected ElementReference Root { get; set; }

    protected string Query { get; private set; } = string.Empty;

    protected bool IsOpen { get; private set; }

    /// <summary>Counted across the groups' chats and their "Show all" rows, as the arrows move.</summary>
    protected int ActiveIndex { get; private set; }

    protected bool IsReady => AppState.IsConversationListLoaded;

    protected string RootClass => IsOpen ? "chat-finder chat-finder--open" : "chat-finder";

    private DotNetObjectReference<ChatFinderComponent>? _selfReference;
    private Task<IAsyncDisposable?>? _keyListener;
    private readonly Dictionary<ConversationKind, IReadOnlySet<string>> _cachedIds = [];

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
            _keyListener = JsInvoker.AttachChatFinder(Root, _selfReference = DotNetObjectReference.Create(this));
    }

    protected IReadOnlyList<ChatFinderGroup> Results() => IsOpen ? ChatFinderResults.Find(AppState, Query) : [];

    protected string HitClass(int index) =>
        index == ActiveIndex ? "chat-finder__hit chat-finder__hit--active" : "chat-finder__hit";

    protected string MoreClass(int index) =>
        index == ActiveIndex ? "link-button chat-finder__more chat-finder__more--active" : "link-button chat-finder__more";

    protected bool IsCached(ChatFinderHit hit) => _cachedIds.TryGetValue(KindOf(hit.List), out var ids) && ids.Contains(hit.Id);

    protected static (string Head, string Found, string Tail) Split(string text, TextMatch? match) => match is { } found
        ? (text[..found.Start], text.Substring(found.Start, found.Length), text[(found.Start + found.Length)..])
        : (text, string.Empty, string.Empty);

    /// <summary>The members of a group, the messages or a channel's posts and the last day, as the lists show them.</summary>
    protected string Facts(ChatFinderHit hit)
    {
        var noun = hit.List == ConversationLists.Channels ? "post" : "message";
        string?[] facts =
        [
            hit.MembersCount is { } members ? NumberFormat.Quantity(members, "member") : null,
            hit.MessagesCount is { } messages ? NumberFormat.Quantity(messages, noun) : null,
            AppState.ListDay(hit.LastMessageDate),
        ];

        return string.Join(FactSeparator, facts.OfType<string>());
    }

    protected async Task OnInput(ChangeEventArgs args)
    {
        var wasOpen = IsOpen;
        Query = args.Value?.ToString() ?? string.Empty;
        IsOpen = Query.Trim().Length > 0;
        ActiveIndex = 0;

        if (IsOpen && !wasOpen)
            await ReadCachedIdsAsync();
    }

    protected async Task OnFocus()
    {
        if (IsOpen || Query.Trim().Length == 0)
            return;

        IsOpen = true;
        await ReadCachedIdsAsync();
    }

    protected void Open(ChatFinderHit hit)
    {
        Clear();
        Navigation.NavigateTo(hit.Route);
    }

    /// <summary>Hands the query to the list's search: an open list re-reads its kept view on the announcement.</summary>
    protected void ShowAll(ChatFinderGroup group)
    {
        var view = AppState.ListView(group.List);
        view.SearchText = Query.Trim();
        view.Page = 1;
        Clear();
        Navigation.NavigateTo(group.List.Route);
        AppState.Notifier.StateHasChangedSafe(StateTopic.DialogsList);
    }

    /// <returns>Whether the search ended: a chat or a list was opened or the search dropped.</returns>
    [JSInvokable]
    public async Task<bool> OnFinderKey(string key)
    {
        var stops = ChatFinderResults.StopsOf(Results());
        var searchEnded = false;
        switch (key)
        {
            case "Escape":
                Clear();
                searchEnded = true;
                break;
            case "Enter" when IsOpen && stops.Count > 0:
                Take(stops[Math.Min(ActiveIndex, stops.Count - 1)]);
                searchEnded = true;
                break;
            case "ArrowDown" or "ArrowUp" when !IsOpen && Query.Trim().Length > 0:
                await OnFocus();
                break;
            case "ArrowDown" when stops.Count > 0:
                ActiveIndex = (ActiveIndex + 1) % stops.Count;
                break;
            case "ArrowUp" when stops.Count > 0:
                ActiveIndex = (ActiveIndex - 1 + stops.Count) % stops.Count;
                break;
        }

        StateHasChanged();
        return searchEnded;
    }

    [JSInvokable]
    public void CloseFinder()
    {
        IsOpen = false;
        StateHasChanged();
    }

    private void Take(ChatFinderStop stop)
    {
        if (stop.Hit is { } hit)
            Open(hit);
        else
            ShowAll(stop.Group);
    }

    // The page's module empties the field itself: written back from here, a late render would drop letters typed since.
    private void Clear()
    {
        Query = string.Empty;
        IsOpen = false;
        ActiveIndex = 0;
    }

    // Read on every opening: a chat downloaded since gets its mark.
    private async Task ReadCachedIdsAsync()
    {
        foreach (var kind in (ConversationKind[])[ConversationKind.Private, ConversationKind.Group, ConversationKind.Channel])
        {
            if (await CachedConversations.ReadIdsAsync(AppState, kind) is { } ids)
                _cachedIds[kind] = ids;
        }
    }

    private static ConversationKind KindOf(DialogListLink list) =>
        list == ConversationLists.Groups ? ConversationKind.Group
        : list == ConversationLists.Channels ? ConversationKind.Channel
        : ConversationKind.Private;

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_keyListener is { } listening && await listening is { } listener)
                await listener.DisposeAsync();
        }
        catch (Exception ex) when (ex is JSDisconnectedException or OperationCanceledException)
        {
            // The circuit is gone, and the page's listeners with it.
        }
        finally
        {
            _selfReference?.Dispose();
            Dispose();
        }
    }
}

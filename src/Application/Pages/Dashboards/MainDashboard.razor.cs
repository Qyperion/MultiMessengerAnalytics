using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

public class MainDashboardComponent : AppStateComponent
{
    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    protected override StateTopic SubscribedTopics => StateTopic.Session | StateTopic.DialogsList;

    public DateTime? SessionCreatedAt => SessionManager.GetSession(AppState.SessionId)?.CreatedAt is { } createdAt
        ? AppState.ToDisplayTime(createdAt)
        : null;

    public IReadOnlyList<ConversationCardInfo> Data =>
        BuildCards(AppState.Dialogs, AppState.Chats, AppState.Channels, AppState.IsConversationListLoaded, AppState.Services.Offers, _kept);

    // Null until the manifests are read, and for a session that keeps no messages: the cards then tell only the date.
    private KeptChats? _kept;
    private bool _isReadingKept;

    protected string? FactsOf(ConversationCardInfo card) =>
        FactsLine(card.KeptCount, AppState.ListDay(card.LastMessageUtc), card.Kind == ConversationKinds.Channels);

    /// <summary>"8 downloaded · last message 02.12.2026"; a channel's last message is a post.</summary>
    internal static string? FactsLine(int? keptCount, string? lastDay, bool isChannels)
    {
        List<string> parts = [];
        if (keptCount is { } kept)
            parts.Add($"{NumberFormat.Integer(kept)} downloaded");
        if (lastDay is not null)
            parts.Add($"{(isChannels ? "last post" : "last message")} {lastDay}");
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    /// <summary>The ids whose messages the cache of the current schema keeps, as the lists' kept mark reads them.</summary>
    public sealed record KeptChats(IReadOnlySet<string> Private, IReadOnlySet<string> Groups, IReadOnlySet<string> Channels);

    protected override async Task OnInitializedAsync()
    {
        if (!IsPrerendering)
            await ReadKeptChatsAsync();
    }

    protected override void OnSubscribedStateChanged()
    {
        if (_kept is not null || _isReadingKept)
        {
            base.OnSubscribedStateChanged();
            return;
        }

        DispatchSubscribedStateChange(async () =>
        {
            await ReadKeptChatsAsync();
            await StateHasChangedSafeAsync();
        });
    }

    private async Task ReadKeptChatsAsync()
    {
        if (_kept is not null || _isReadingKept || AppState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return;

        _isReadingKept = true;
        try
        {
            var ids = await Task.Run(() => CachedManifests.ReadIdsOfEachAsync(
                cache, ConversationKind.Private, ConversationKind.Group, ConversationKind.Channel));
            _kept = new KeptChats(ids[ConversationKind.Private], ids[ConversationKind.Group], ids[ConversationKind.Channel]);
        }
        catch (Exception ex)
        {
            // The count is a hint; a failed read leaves the cards with their dates.
            Log.Warning(ex, "Failed to read the kept chats for Home");
        }
        finally
        {
            _isReadingKept = false;
        }
    }

    // The providers write an account field they do not have as an empty string, not as null.
    internal static string ValueOrMissing(string? value) => string.IsNullOrEmpty(value) ? Placeholder.Missing : value;

    protected bool ShowsAccountPhone => ShowsPhone(AppState.Services.Tells(ProviderData.PeopleContacts), AppState.User?.Phone);

    /// <summary>A source of contacts keeps the line for a hidden number; another shows it only for a number it has.</summary>
    internal static bool ShowsPhone(bool tellsContacts, string? phone) => tellsContacts || !string.IsNullOrEmpty(phone);

    protected const int ProfileAvatarPixels = 88;

    protected bool ShowsAccountDetails { get; private set; }

    protected void ToggleAccountDetails() => ShowsAccountDetails = !ShowsAccountDetails;

    protected IReadOnlyList<string> ProfileFacts => FactsOf(AppState.User?.UserName, AppState.User?.Phone);

    /// <summary>The handle and the number the account has; a missing one is left to the details.</summary>
    internal static IReadOnlyList<string> FactsOf(string? username, string? phone) =>
    [
        .. string.IsNullOrEmpty(username) ? Array.Empty<string>() : [UsernameLabel.Of(username)],
        .. string.IsNullOrEmpty(phone) ? Array.Empty<string>() : [PhoneNumber.International(phone)],
    ];

    protected IReadOnlyList<AccountDetail> AccountDetails => DetailsOf(
        AppState.OwnerUserId, AppState.User?.UserName, AppState.User?.FirstName, AppState.User?.LastName,
        AppState.User?.Phone, ShowsAccountPhone, AppState.SessionId, SessionCreatedAt);

    public sealed record AccountDetail(string Label, string Value);

    /// <summary>The fields the profile line leaves out; a missing username or a hidden number shows here as missing,
    /// where the line would only drop it.</summary>
    internal static IReadOnlyList<AccountDetail> DetailsOf(
        string? userId, string? username, string? firstName, string? lastName, string? phone, bool showsPhone,
        string? sessionId, DateTime? sessionCreatedAt)
    {
        List<AccountDetail> details = [new("User ID", ValueOrMissing(userId))];
        if (string.IsNullOrEmpty(username))
            details.Add(new("Username", Placeholder.Missing));
        details.Add(new("First name", ValueOrMissing(firstName)));
        details.Add(new("Last name", ValueOrMissing(lastName)));
        if (showsPhone && string.IsNullOrEmpty(phone))
            details.Add(new("Phone", Placeholder.Missing));
        details.Add(new("Session ID", sessionId ?? Placeholder.Missing));
        details.Add(new("Session creation time", DateFormat.DayAndTime(sessionCreatedAt) ?? Placeholder.Missing));
        return details;
    }

    /// <summary>The lists of the menu, so a card never opens a section the menu does not have.</summary>
    /// <param name="kept">Null when the kept chats are unknown: no card then counts them.</param>
    internal static List<ConversationCardInfo> BuildCards(
        DtoDialog[] dialogs, DtoChat[] chats, DtoChannel[] channels, bool isListLoaded,
        Func<ConversationKinds, bool>? offers = null, KeptChats? kept = null)
    {
        IReadOnlyList<ListedConversation> ConversationsOf(DialogListLink list) => list.Kind switch
        {
            ConversationKinds.Groups => [.. chats.Select(chat => new ListedConversation(chat.Id, chat.LastMessageDate))],
            ConversationKinds.Channels => [.. channels.Select(channel => new ListedConversation(channel.Id, channel.LastMessageDate))],
            _ => [.. dialogs.Where(list.Holds).Select(dialog => new ListedConversation(dialog.Id?.Id, dialog.LastMessageDate))],
        };

        return [.. ConversationLists.Shown(offers)
            .Select(list => isListLoaded ? Card(list, ConversationsOf(list), kept) : Card(list))];
    }

    private static ConversationCardInfo Card(DialogListLink list) => new()
    {
        ConversationType = list.Title,
        Kind = list.Kind,
        Icon = IconOf(list.Kind),
        Url = list.Route,
    };

    private sealed record ListedConversation(string? Id, DateTime? LastMessageDate);

    private static ConversationCardInfo Card(DialogListLink list, IReadOnlyList<ListedConversation> conversations, KeptChats? kept)
    {
        var keptIds = list.Kind switch
        {
            ConversationKinds.Groups => kept?.Groups,
            ConversationKinds.Channels => kept?.Channels,
            _ => kept?.Private,
        };
        return Card(list) with
        {
            ConversationsCount = conversations.Count,
            KeptCount = keptIds is null ? null : conversations.Count(conversation => conversation.Id is { } id && keptIds.Contains(id)),
            LastMessageUtc = conversations.Max(conversation => conversation.LastMessageDate),
        };
    }

    private static Icon IconOf(ConversationKinds kind) => kind switch
    {
        ConversationKinds.Bots => Fas.Robot,
        ConversationKinds.Groups => Fas.Users,
        ConversationKinds.Channels => Fas.Bullhorn,
        _ => Fas.User,
    };

    public sealed record ConversationCardInfo
    {
        public required string ConversationType { get; init; }

        public required ConversationKinds Kind { get; init; }

        /// <summary>Null while the conversation list is still loading.</summary>
        public int? ConversationsCount { get; init; }

        /// <summary>Null when the session keeps no messages or their manifests are not read yet.</summary>
        public int? KeptCount { get; init; }

        public DateTime? LastMessageUtc { get; init; }

        public required Icon Icon { get; init; }

        public required string Url { get; init; }
    }
}

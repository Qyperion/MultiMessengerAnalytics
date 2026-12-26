using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

internal static class DialogStatsFixture
{
    public const int MinAttributedReactions = StatisticsDisplayConstants.Interactions.MinAttributedReactionsForSubTab;

    public static TestComponent BuildComponent(string dialogId, DialogAnalysisResult stats, string? ownerUserId = null)
    {
        var appState = new ScopedAppState();
        if (ownerUserId is not null)
            appState.User = new DtoUser { Id = ownerUserId };
        appState.Residency.PublishStatistics(dialogId, stats);

        var component = new TestComponent();
        component.SetDependencies(appState, dialogId);
        return component;
    }

    public static TestComponent BuildEmptyComponent(string dialogId, EmptyConversationKind kind, string ownerUserId)
    {
        var appState = new ScopedAppState { User = new DtoUser { Id = ownerUserId } };
        appState.Residency.MarkEmptyConversation(dialogId, kind);

        var component = new TestComponent();
        component.SetDependencies(appState, dialogId);
        return component;
    }

    public static DialogAnalysisResult BuildGroup(
        bool withCalls = true, bool withGroupCall = false, bool withMentions = false, bool withVoice = true,
        bool withReactions = true, bool withForwards = true, bool withInvites = true,
        int attributedReactions = MinAttributedReactions)
    {
        var (messages, users) = GroupConversation.Build(userCount: 6, includeServiceMessages: false, includeMentions: withMentions);
        var corpus = (withCalls ? messages : WithoutCalls(messages)).ToList();
        if (!withVoice)
            DropVoiceAndVideo(corpus);
        if (withReactions)
            AttributeReactions(corpus, users, attributedReactions);
        else
            DropReactions(corpus);
        if (!withForwards)
            DropForwards(corpus);
        if (withGroupCall)
            corpus.Add(new Message
            {
                MessageId = "video-chat",
                FromId = users[0].Id,
                Date = corpus[^1].Date.AddHours(1),
                Text = string.Empty,
                Call = new Call { Type = CallType.GroupCall, Duration = 600 },
                Reactions = [],
            });

        var roster = users
            .Select((user, index) => new ChatMember(
                user.Id,
                JoinedDate: null,
                InviterUserId: withInvites && index > 0 ? users[0].Id : null,
                index == 0 ? ChatMemberRank.Creator : ChatMemberRank.Member))
            .ToList();

        return new DialogAnalysisResult("g", "Project Team", corpus, users, new StatisticsConfiguration(), DialogKind.Group, roster);
    }

    public static DialogAnalysisResult BuildPrivate(
        bool withCalls = true, bool counterpartIsBot = false, bool withVoice = true, bool withReactions = true,
        bool withForwards = true, string dialogId = "p")
    {
        var (messages, users) = CharacterizationDialog.Build();
        users[1].IsBot = counterpartIsBot;
        var corpus = (withCalls ? messages : WithoutCalls(messages)).ToList();
        if (!withVoice)
            DropVoiceAndVideo(corpus);
        if (!withReactions)
            DropReactions(corpus);
        if (!withForwards)
            DropForwards(corpus);

        return Analyses.PrivateChat(dialogId, "Private", corpus, users);
    }

    private static List<Message> WithoutCalls(IEnumerable<Message> messages) =>
        messages.Where(message => message.Call.Type == CallType.None).ToList();

    private static void DropVoiceAndVideo(IEnumerable<Message> messages)
    {
        foreach (var message in messages.Where(message => message.Media.Type is MediaType.VoiceMsg or MediaType.VideoMsg))
            message.Media = new Media();
    }

    private static void DropReactions(IEnumerable<Message> messages)
    {
        foreach (var message in messages)
            message.Reactions = [];
    }

    // The fixture's own reactions name no reactor.
    private static void AttributeReactions(IEnumerable<Message> messages, IReadOnlyList<User> users, int count)
    {
        foreach (var message in messages.Take(count))
        {
            var reactor = users.First(user => user.Id != message.FromId).Id;
            message.Reactions.Add(new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = [reactor] });
        }
    }

    private static void DropForwards(IEnumerable<Message> messages)
    {
        foreach (var message in messages)
            message.IsForwarded = false;
    }

    public sealed class TestComponent : DialogStatsComponent
    {
        public void SetDependencies(ScopedAppState appState, string dialogId)
        {
            AppState = appState;
            DialogId = dialogId;
        }

        public void UseProvider(ProviderData data) =>
            AppState.Services.DataProvider = new FakeDataProvider { Data = data };

        public void UseImport(DateTime dataEndsAtUtc, bool chatsEndApart)
        {
            AppState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };
            AppState.Services.DataEndsAtUtc = dataEndsAtUtc;
            AppState.Services.ChatsEndApart = chatsEndApart;
        }

        public ShownPeriod GetShownPeriod() => ShownPeriod;

        public void SetRoster(string dialogId, params string[] userIds) =>
            AppState.Residency.PublishStatistics(dialogId, FullStatistics!, new DtoChatRoster
            {
                Users = userIds.Select(id => new DtoUser { Id = id }).ToList(),
            });

        public void SetRoster(string dialogId, IReadOnlyList<string> participantIds, IReadOnlyList<string> leaverIds) =>
            AppState.Residency.PublishStatistics(dialogId, FullStatistics!, new DtoChatRoster
            {
                Users = participantIds.Concat(leaverIds).Select(id => new DtoUser { Id = id }).ToList(),
                Participants = participantIds.Select(id => new DtoChatParticipant { UserId = id }).ToList(),
            });

        public IReadOnlyList<StatTabDefinition> VisibleTabs => VisibleStatTabs.ToList();

        public IReadOnlyList<string> GetVisibleTabKeys() => VisibleStatTabs.Select(tab => tab.Key).ToList();
        public IReadOnlyList<string> GetChildKeys(string parentKey) =>
            VisibleStatTabs.First(tab => tab.Key == parentKey).Children.Select(child => child.Key).ToList();
        public string GetTabTitle(string key) => VisibleStatTabs.First(tab => tab.Key == key).Title;
        public string? ResolveSubTabKey(string parentKey, string requestedKey) =>
            StatTabUrlState.ResolveSubTabKey(VisibleStatTabs.First(tab => tab.Key == parentKey), requestedKey);
        public bool GetIsGroup() => IsGroup;
        public int GetMemberCount() => Headcount?.Members ?? 0;
        public int GetAuthorCount() => Headcount?.Authors ?? 0;
        public string? GetParticipantCountLabel() => Headcount?.Label;
        public IReadOnlyList<string> GetHeaderFacts() => HeaderFactLabels;
        public OwnerAvatarPlace GetOwnerAvatar() => OwnerAvatar;
        public DialogListLink GetParentList() => ParentList;
        public string? GetFallbackTitle() => FallbackTitle;
        public string GetExportDialogName() => ExportDialogName;
        public void SetDialogs(params DtoDialog[] dialogs) => AppState.Dialogs = dialogs;
        public void SetChats(params DtoChat[] chats) => AppState.Chats = chats;
        public bool GetIsSavedMessages() => IsSavedMessages;
        public bool GetOffersWrapped() => OffersWrapped;
        public bool GetOffersExport() => ExportedHistory is not null;
        public string GetEmptyConversationText() => EmptyConversationText;
        public StatTabLinks GetTabLinks() =>
            TabLinksFor(FullStatistics ?? throw new InvalidOperationException("No statistics were published for this dialog."));
    }
}

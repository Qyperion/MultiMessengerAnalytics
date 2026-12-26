using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

public class GroupsDashboardComponent : ScoutingListDashboardComponent<GroupTableRowViewModel>
{
    protected override ConversationKinds ListedKind => ConversationKinds.Groups;

    protected override DialogListLink List => ConversationLists.Groups;

    // Not the dialog queue: it belongs to the private list and would leave this panel stuck on "loading".
    protected override bool IsScoutingInProgress => AppState.IsGroupScouting;

    protected override ConversationKind Kind => ConversationKind.Group;

    protected bool ShowsMembers => AppState.Services.Tells(ProviderData.Roster);

    protected override bool ShowsColumn(string field) => field != nameof(GroupTableRowViewModel.MembersCount) || ShowsMembers;

    protected override string ListNoun => "group";

    protected override string PhotosLabel => "Group photos";

    protected override IEnumerable<GroupTableRowViewModel> SourceRows => AppState.Chats
        .Select(chat => new GroupTableRowViewModel(chat));

    protected override IEnumerable<string> SearchableValues(GroupTableRowViewModel row) => [row.ConversationId, row.Name];

    protected override Task StartScoutingAsync() => Orchestrator.StartGroupScoutingAsync(AppState);
}

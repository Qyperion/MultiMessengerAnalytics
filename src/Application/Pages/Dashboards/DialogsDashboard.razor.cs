using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

public class DialogsDashboardComponent : ScoutingListDashboardComponent<DialogTableRowViewModel>
{
    [Parameter]
    public bool IsBots { get; set; }

    protected override ConversationKinds ListedKind => IsBots ? ConversationKinds.Bots : ConversationKinds.Private;

    // Dialogs and bots share one scout and its stores, so a refresh from either tab re-counts both.
    protected override ConversationKind Kind => ConversationKind.Private;

    protected override string ListNoun => IsBots ? "bot" : "private chat";

    protected override string EmptyNoun => IsBots ? "bot" : "chat";

    protected override string PhotosLabel => "Profile photos";

    protected override DialogListLink List => IsBots ? ConversationLists.Bots : ConversationLists.PrivateChats;

    protected override IEnumerable<DialogTableRowViewModel> SourceRows => AppState.Dialogs
        .Where(IsInThisTab)
        .Select(dialog => new DialogTableRowViewModel(dialog, AppState.OwnerUserId, AppState.Services.OwnChatName));

    protected bool ShowsContacts => AppState.Services.Tells(ProviderData.PeopleContacts);

    protected override bool ShowsColumn(string field) => field switch
    {
        nameof(DialogTableRowViewModel.UserName) => ShowsContacts,
        nameof(DialogTableRowViewModel.Phone) => ShowsContacts && !IsBots,
        _ => true,
    };

    protected override IEnumerable<string> SearchableValues(DialogTableRowViewModel row) => ShowsContacts
        ? [row.ConversationId, row.Name, PhoneNumber.International(row.Phone)]
        : [row.ConversationId, row.Name];

    protected override string? SearchableUsername(DialogTableRowViewModel row) => ShowsContacts ? row.UserName : null;

    protected override Task StartScoutingAsync() => Orchestrator.StartDialogScoutingAsync(AppState);

    protected override void OnPageShown() => Prioritize([.. CurrentPageRows().Select(row => row.Id)]);

    private bool IsInThisTab(DtoDialog dialog) => List.Holds(dialog);

    private void Prioritize(DialogId[] dialogIds)
    {
        lock (AppState.Lock)
        {
            var dialogs = AppState.DialogScoutingQueue.Where(x => dialogIds.Contains(x.Id)).Reverse().ToArray();
            foreach (var dialog in dialogs)
            {
                AppState.DialogScoutingQueue.Remove(dialog);
                AppState.DialogScoutingQueue.AddFirst(dialog);
            }
        }
    }
}

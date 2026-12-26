using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Web;

namespace MultiMessengerAnalytics.Application.Pages;

public class GlossaryComponent : AppStateComponent
{
    // The session's messenger decides which sections there are, and it may arrive after the first render.
    protected override StateTopic SubscribedTopics => StateTopic.Settings | StateTopic.Session;

    protected GlossaryScope Scope { get; set; }

    protected string? SearchText { get; set; }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        Scope = GlossaryView.ParseScope(HttpUtility.ParseQueryString(new Uri(Navigation.Uri).Query)[AppRoutes.GlossaryScopeQueryKey]);
    }

    protected IEnumerable<GlossaryScope> Scopes => GlossaryView.ScopesOf(AppState.Services.Offers);

    protected string Facts =>
        $"{NumberFormat.Quantity(RowsOf(ShownScope, search: null).Sum(section => section.Rows.Count), "metric")} · " +
        "what each number means, how it is computed and which threshold it uses · thresholds show the current Settings";

    /// <summary>Null in the Full view, whose tabs are the ones the places name.</summary>
    protected string? PlacesNote => AppState.Settings.HasFlag(UserSettings.SimpleView)
        ? "Where a metric is shown is named by the tabs of the Full view; the Simple view shows the main ones of them — switch to Full in the top bar to reach the rest."
        : null;

    // An address can name a scope this messenger has nothing in.
    private GlossaryScope ShownScope => Scopes.Contains(Scope) ? Scope : GlossaryScope.All;

    protected IReadOnlyList<GlossarySectionRows> Sections => RowsOf(ShownScope, SearchText);

    private IReadOnlyList<GlossarySectionRows> RowsOf(GlossaryScope scope, string? search) =>
        GlossaryView.Build(scope, search, MetricHelpContext.Of(AppState.StatisticsSettings), AppState.Services.Offers, AppState.Services.Tells);

    protected string NothingFoundText => $"No metric matches “{SearchText?.Trim()}”.";
}

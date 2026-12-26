using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ConversationListToolbarComponent : ComponentBase
{
    /// <summary>False when the provider's list cannot change, so there is nothing to refresh.</summary>
    [Parameter] public bool OffersRefresh { get; set; } = true;

    [Parameter] public bool IsRefreshBlocked { get; set; }

    [Parameter] public bool IsRefreshing { get; set; }

    /// <summary>True reloads the photos as well.</summary>
    [Parameter] public EventCallback<bool> OnRefresh { get; set; }

    [Parameter] public string? SearchText { get; set; }

    /// <summary>Raised on every keystroke and again on Enter or blur with the same text.</summary>
    [Parameter] public EventCallback<string?> OnSearch { get; set; }
}

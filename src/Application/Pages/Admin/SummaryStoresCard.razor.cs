using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class SummaryStoresCardComponent : ComponentBase
{
    /// <summary>Null while the stores are counted.</summary>
    [Parameter]
    public IReadOnlyList<SummaryStoreViewModel>? Stores { get; set; }

    /// <summary>Clears the summary stores of these names.</summary>
    [Parameter]
    public EventCallback<IEnumerable<string>> OnClear { get; set; }

    protected bool HasNoSummaries => Stores is null || Stores.All(store => store.IsEmpty);

    protected IEnumerable<string> StoreNames => Stores?.Select(store => store.StoreName) ?? [];
}

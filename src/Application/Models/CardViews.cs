namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The view each card of one conversation's statistics page was switched to, and the members picked in it. The
/// page keeps them because a new period, or the other of the simple and full views, rebuilds every tab, and a card should
/// open the way it was left.</summary>
public sealed class CardViews
{
    private readonly Dictionary<string, object> _views = new(StringComparer.Ordinal);

    public static string KeyOf(object component, string card) => $"{component.GetType().FullName}:{card}";

    public TView Get<TView>(string key, TView fallback) where TView : notnull =>
        _views.TryGetValue(key, out var view) && view is TView kept ? kept : fallback;

    public void Set<TView>(string key, TView view) where TView : notnull => _views[key] = view;

    public void Clear() => _views.Clear();
}

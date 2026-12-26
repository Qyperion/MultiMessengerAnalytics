namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>One step of a page's breadcrumbs after Home; one without a route is plain text.</summary>
public sealed record PageCrumb(string Title, string? Route = null)
{
    public static PageCrumb Diagnostics { get; } = new("Diagnostics");

    public static PageCrumb Of(DialogListLink list) => new(list.Title, list.Route);
}

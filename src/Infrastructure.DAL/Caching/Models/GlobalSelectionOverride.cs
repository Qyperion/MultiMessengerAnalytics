using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

/// <summary>Kind-qualified: private-dialog and basic-group ids are separate Telegram namespaces.</summary>
public sealed record GlobalSelectionOverride
{
    public DialogKind Kind { get; init; }
    public string DialogId { get; init; } = string.Empty;
    public bool Included { get; init; }
}

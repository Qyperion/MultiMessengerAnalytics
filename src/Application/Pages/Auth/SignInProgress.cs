using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>Outlives the sign-in page, so the About page or the browser's Back returns to the same step.</summary>
public sealed class SignInProgress
{
    public OwnApiIdInput OwnApiId { get; } = new();

    /// <summary>The messenger whose ways in are open; null on the list of messengers.</summary>
    public string? MessengerName { get; set; }

    public SessionInfo? PendingSession { get; set; }

    public IDataProvider? DataProvider { get; set; }

    public IAuthProvider? Step { get; set; }

    /// <summary>The part of an export the file step asks for after another one is in; null on any other step.</summary>
    public FileImportWay? AddedPart { get; set; }

    /// <summary>Where the file step of <see cref="AddedPart"/> goes back to.</summary>
    public FileImportedAuthProvider? ImportedBefore { get; set; }
}

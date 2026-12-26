namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public class SessionInfo
{
    public string SessionId { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public string DecryptionKey { get; set; } = string.Empty;

    /// <summary>The key was stored by another Windows account or on another computer: <see cref="DecryptionKey"/> is as
    /// stored and opens nothing, and only a new sign-in of the account brings its chats back.</summary>
    public bool IsKeyLost { get; set; }

    public string AccountName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;

    /// <summary>Null while the sign-in is pending.</summary>
    public string? AccountId { get; set; }

    /// <summary>Set for an account whose <see cref="AccountId"/> another saved account has as well, as an id made from a
    /// name can be: what tells it from that one, the same for every session of the account.</summary>
    public string? NamesakeKey { get; set; }

    /// <summary>Without the "@"; null when the sign-in does not tell it.</summary>
    public string? UserName { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime LastUsedAt { get; set; }

    /// <summary>While true the JWT exists only so the cache can derive its AES key during sign-in; layouts must not
    /// treat the user as signed in.</summary>
    public bool IsPending { get; set; }

    /// <summary>By claim type; every JWT the session is activated with starts from them.</summary>
    public Dictionary<string, string> Preferences { get; set; } = [];

    /// <summary>The first-run dialog keeps opening, on either host, until the user confirms it.</summary>
    public bool AwaitsFirstSetup { get; set; }

    /// <summary>A data URI kept here because the sign-in page shows it before any encrypted cache is open.</summary>
    public string? PhotoSrc { get; set; }

    /// <summary>Set for a session whose data is a snapshot, such as an imported export: when its newest message was
    /// sent. Kept here because the sign-in page shows it before any encrypted cache is open.</summary>
    public DateTime? DataEndsAt { get; set; }

    public string DisplayName =>
        !string.IsNullOrWhiteSpace(AccountName) ? AccountName
        : !string.IsNullOrWhiteSpace(Phone) ? Phone
        : $"Account {SessionId?[..Math.Min(8, SessionId.Length)]}";
}

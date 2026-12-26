using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="IsImport">The account's data is an imported file, not a live sign-in.</param>
public sealed record SavedAccount(string SessionId, string Name, string Details, string? PhotoSrc, bool IsImport = false)
{
    /// <summary>Tells apart the accounts of different messengers, whose imports otherwise read the same.</summary>
    public string ProviderName { get; init; } = string.Empty;

    /// <summary>The account's provider would not open it just now: its data or sign-in can no longer be read, so the
    /// row leads to the provider's sign-in, which comes back to this account.</summary>
    public bool NotOpened { get; init; }

    /// <summary>The connection dropped while the account was opening: the account is fine and continues as usual.</summary>
    public bool ConnectionDropped { get; init; }

    public string GoText => (NotOpened, IsImport) switch
    {
        (false, _) => "Continue →",
        (true, true) => "Import again →",
        (true, false) => "Sign in again →",
    };

    public string? Hint => (NotOpened, IsImport) switch
    {
        (true, true) => "Import the export again to bring its chats back to this account.",
        (true, false) => "Sign in again to come back to this account.",
        _ when ConnectionDropped => "The connection dropped while this account was opening. Check your internet connection, then continue.",
        _ => null,
    };

    /// <summary>Whether another of the saved accounts of the messenger reads the same, so the username has to tell them
    /// apart.</summary>
    public static bool HasNamesake(SessionInfo session, IEnumerable<SessionInfo> saved) => saved.Any(other =>
        other.SessionId != session.SessionId
        && string.Equals(other.ProviderName, session.ProviderName, StringComparison.Ordinal)
        && string.Equals(other.DisplayName, session.DisplayName, StringComparison.Ordinal));

    /// <param name="hasNamesake"><see cref="HasNamesake"/></param>
    public static SavedAccount Of(
        SessionInfo session, DateTime nowUtc, bool isImport = false, bool notOpened = false, bool connectionDropped = false, bool hasNamesake = false)
    {
        var zones = ZonesOf(session);
        var culture = CultureOf(session);

        // An import is told apart by its tag and by where its data ends; the provider's name would only repeat the tag.
        // An account that would not open says why in place of when it was last used.
        string[] details =
        [
            notOpened ? NotOpenedReason(isImport) : string.Empty,
            isImport ? string.Empty : session.ProviderName,
            PhoneNumber.Masked(session.Phone),
            hasNamesake ? AtUserName(session) : string.Empty,
            isImport && session.DataEndsAt is { } dataEndsAt ? MessagesUpTo(dataEndsAt, zones, culture) : string.Empty,
            notOpened ? string.Empty : LastUsed(session.LastUsedAt, nowUtc, zones, culture),
        ];
        return new SavedAccount(
            session.SessionId,
            session.DisplayName,
            string.Join(" · ", details.Where(part => part.Length > 0)),
            string.IsNullOrEmpty(session.PhotoSrc) ? null : session.PhotoSrc,
            isImport)
        {
            ProviderName = session.ProviderName,
            NotOpened = notOpened,
            ConnectionDropped = connectionDropped,
        };
    }

    private static string NotOpenedReason(bool isImport) =>
        isImport ? "Its chats can no longer be read here" : "Its sign-in no longer works here";

    /// <summary>What the account menu says under the name of an imported account: where its messages end.</summary>
    /// <param name="hasNamesake"><see cref="HasNamesake"/></param>
    public static string ImportLabel(SessionInfo session, bool hasNamesake = false)
    {
        string[] parts =
        [
            session.ProviderName,
            hasNamesake ? AtUserName(session) : string.Empty,
            session.DataEndsAt is { } dataEndsAt ? MessagesUpTo(dataEndsAt, ZonesOf(session), CultureOf(session)) : string.Empty,
        ];
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    private static string AtUserName(SessionInfo session) => session.UserName is { Length: > 0 } userName ? $"@{userName}" : string.Empty;

    public static string MessagesUpTo(DateTime dataEndsAt, ZoneTimeline zones, CultureInfo culture) =>
        $"messages up to {DateOnly.FromDateTime(dataEndsAt.ToZone(zones)).ToString("d", culture)}";

    public static string LastUsed(DateTime lastUsed, DateTime nowUtc, ZoneTimeline zones, CultureInfo culture)
    {
        // LiteDB hands stored dates back in local time, which the projection reads as the same moment.
        var day = DateOnly.FromDateTime(lastUsed.ToZone(zones));
        var today = DateOnly.FromDateTime(nowUtc.ToZone(zones));

        if (day == today)
            return "last used today";

        return day == today.AddDays(-1)
            ? "last used yesterday"
            : $"last used {day.ToString("d", culture)}";
    }

    private static ZoneTimeline ZonesOf(SessionInfo session) =>
        ZoneTimeline.FromClaims(
            session.Preferences.GetValueOrDefault(CustomClaimTypes.Timezone),
            session.Preferences.GetValueOrDefault(CustomClaimTypes.ZonePeriods))
        ?? new ZoneTimeline(TimeZoneInfo.Local);

    private static CultureInfo CultureOf(SessionInfo session) =>
        RegionalFormatOption.Resolve(session.Preferences.GetValueOrDefault(CustomClaimTypes.RegionalFormat), CultureInfo.CurrentCulture);
}

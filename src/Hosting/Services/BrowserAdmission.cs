using Microsoft.AspNetCore.Http;

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.Hosting.Services;

/// <summary>
/// Tells the browser the app has opened from every other client. A stored sign-in is the server's own, so whoever
/// reaches the server is signed in, and a loopback port is open to every program and every user of the computer. The
/// app's browser comes by a link that works once and gets a cookie that holds until the app closes.
/// </summary>
public sealed class BrowserAdmission
{
    internal const string EntryPath = "/enter";
    internal const string TicketParameter = "ticket";
    internal const string CookieName = "Admission";

    private readonly string _pass = NewSecret();
    private readonly ConcurrentDictionary<string, bool> _tickets = new(StringComparer.Ordinal);

    /// <param name="address">Where the server listens.</param>
    public Uri NewEntryLink(Uri address)
    {
        var ticket = NewSecret();
        _tickets[ticket] = true;
        return new Uri(address, $"{EntryPath}?{TicketParameter}={ticket}");
    }

    internal bool TryAdmit(HttpContext context)
    {
        if (context.Request.Query[TicketParameter] is not [{ } ticket] || !_tickets.TryRemove(ticket, out _))
            return false;

        context.Response.Cookies.Append(CookieName, _pass, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict });
        return true;
    }

    internal bool IsAdmitted(HttpRequest request) =>
        request.Cookies[CookieName] is { } pass
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(pass), Encoding.UTF8.GetBytes(_pass));

    private static string NewSecret() => RandomNumberGenerator.GetHexString(64, lowercase: true);
}

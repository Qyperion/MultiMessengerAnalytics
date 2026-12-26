using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Auth;

/// <summary>What opens a session's data lies in the same folder as the data, so on Windows it is stored readable only to
/// the Windows account that wrote it: a copy of the folder opens nothing. Other systems have no such store, and there a
/// secret is kept as it is.</summary>
internal static class AccountSecret
{
    private const string ProtectedPrefix = "dpapi:";

    public static string Protect(string secret) => OperatingSystem.IsWindows()
        ? ProtectedPrefix + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), optionalEntropy: null, DataProtectionScope.CurrentUser))
        : secret;

    /// <returns>False for a secret of another Windows account or another computer.</returns>
    public static bool TryRead(string stored, [NotNullWhen(true)] out string? secret)
    {
        secret = stored;
        if (!stored.StartsWith(ProtectedPrefix, StringComparison.Ordinal))
            return true;

        secret = null;
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            var bytes = Convert.FromBase64String(stored[ProtectedPrefix.Length..]);
            secret = Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser));
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return false;
        }
    }
}

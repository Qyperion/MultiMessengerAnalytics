using System.Globalization;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public static class RegionalFormatClaim
{
    /// <returns><see langword="null"/> for the system region or a culture this machine does not know.</returns>
    public static CultureInfo? Parse(string? cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
            return null;

        try
        {
            return CultureInfo.GetCultureInfo(cultureName);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}

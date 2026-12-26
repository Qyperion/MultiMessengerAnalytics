using System.Globalization;

namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>A length in CSS pixels, written the way CSS reads it whatever the circuit's culture.</summary>
public static class CssPx
{
    public static string Of(int px) => string.Create(CultureInfo.InvariantCulture, $"{px}px");
}

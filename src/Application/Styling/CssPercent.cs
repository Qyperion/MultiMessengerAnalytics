using System.Globalization;

namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>A share of the parent's size, written the way CSS reads it whatever the circuit's culture.</summary>
public static class CssPercent
{
    /// <param name="percent">0..100.</param>
    public static string Of(double percent) => string.Create(CultureInfo.InvariantCulture, $"{percent:0.#}%");
}

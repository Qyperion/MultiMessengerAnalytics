using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>An empty <see cref="CultureName"/> means "use the system region".</summary>
public record RegionalFormatOption(string DisplayName, string CultureName)
{
    public const string SystemDefaultName = "System default";

    // The system-region sentinel must stay first so it is the head of the picker.
    public static IReadOnlyList<RegionalFormatOption> All { get; } =
    [
        new(SystemDefaultName, string.Empty),
        .. CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .OrderBy(culture => culture.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(culture => new RegionalFormatOption(culture.DisplayName, culture.Name)),
    ];

    /// <summary>The time is past noon, where a 12-hour and a 24-hour clock differ.</summary>
    public static string Preview(CultureInfo culture)
    {
        var moment = new DateTime(2026, 1, 31, 17, 45, 0);
        return $"{1234567.89.ToString("N2", culture)} · {moment.ToString("d", culture)} · {moment.ToString("t", culture)}";
    }

    /// <summary><paramref name="fallback"/> for the system sentinel or a culture this machine does not know.</summary>
    public static CultureInfo Resolve(string? cultureName, CultureInfo fallback) =>
        RegionalFormatClaim.Parse(cultureName) ?? fallback;
}

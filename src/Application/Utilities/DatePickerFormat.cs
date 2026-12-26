using System.Globalization;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>
/// AntDesign pickers format with the interface culture (en-US), which fills a pattern's "/" with its own separator, so
/// the regional separator is baked in.
/// </summary>
public static class DatePickerFormat
{
    public static string ShortDate
    {
        get
        {
            var format = CultureInfo.CurrentCulture.DateTimeFormat;
            return format.ShortDatePattern.Replace("/", format.DateSeparator, StringComparison.Ordinal);
        }
    }
}

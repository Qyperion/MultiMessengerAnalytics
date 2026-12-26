using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>A select that finds one chat by its name: the page's highlight and the comparison card's pickers.</summary>
public static class GlobalChatSelect
{
    public const int WidthPx = 260;

    public static string Style { get; } = WidthStyle(WidthPx);

    public static string WidthStyle(int widthPx) => string.Create(CultureInfo.InvariantCulture, $"width: {widthPx}px;");
}

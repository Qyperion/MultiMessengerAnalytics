using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>How much each statistics view shows, in the words of the choice between them. The tab counts are read from
/// the chat page's tab tree; the charts are a floor that <c>StatisticsViewScaleTests</c> holds against the tabs' markup.</summary>
public static class StatisticsViewScale
{
    public const string SettingName = "Default statistics view";

    /// <summary>The charts of the chat, channel and Global tabs are no fewer.</summary>
    public const int ChartsFloor = 100;

    public static int SimpleChatTabs => DialogStatTabs.SimpleView.Count;

    public static int FullChatTabs => DialogStatTabs.StatisticsTabsCount;

    /// <summary>"Up to": some tabs belong only to a group or to a kind of data the source may not tell.</summary>
    public static string SimpleScale => $"Up to {NumberFormat.Integer(SimpleChatTabs)} main tabs per chat";

    public static string FullScale =>
        $"Up to {NumberFormat.Integer(FullChatTabs)} tabs per chat · {NumberFormat.Integer(ChartsFloor)}+ charts · hundreds of metrics";
}

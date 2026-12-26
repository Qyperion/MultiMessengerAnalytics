using Microsoft.Playwright;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>A chat's, channel's or Global statistics page.</summary>
public static class StatisticsPage
{
    /// <summary>The figure of the score card with this title on the shown tab.</summary>
    public static ILocator Kpi(IPage page, string title)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator($".kpi-card:has(.ant-statistic-title:text-is(\"{title}\")) .kpi-card__figure");
    }
}

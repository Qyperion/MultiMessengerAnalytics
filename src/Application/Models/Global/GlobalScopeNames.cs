using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Models.Global;

public static class GlobalScopeNames
{
    public const string Me = "Me";
    public const string All = ChartStatistics.AllSeriesName;

    public static string Others(DialogKind scope) => scope == DialogKind.Group ? "Other members" : "Partners";
}

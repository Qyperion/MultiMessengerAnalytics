using AntDesign;

namespace MultiMessengerAnalytics.Hosting.Localization;

/// <summary>The hint over a sortable column's title: AntDesign's own English reads "Click sort by ascend".</summary>
internal static class TableSortTexts
{
    /// <summary>For the whole process: the provider hands every table the one locale object of the language.</summary>
    public static void Use()
    {
        var table = LocaleProvider.GetLocale(InterfaceCulture.Name).Table;
        table.TriggerAsc = "Click to sort ascending";
        table.TriggerDesc = "Click to sort descending";
        table.CancelSort = "Click to clear sorting";
    }
}

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    /// <summary>Blazor-ApexCharts sends an <c>object</c> option as a plain string; its script evals an
    /// <c>{"@eval": …}</c> object into a function.</summary>
    private static Dictionary<string, string> AsJsFunction(string code) => new() { ["@eval"] = code };

    private const string UtcDateFormatJs = """
        function(val) {
            if (val === undefined || val === null) return '';
            var date = new Date(val);
            return regionalFormat.date(new Date(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate()));
        }
        """;

    private const string LastValuePlaceholder = "LAST_VALUE";

    private const string NearestYearFormatJs = """
        function(val) {
            if (val === undefined || val === null || val > LAST_VALUE) return '';
            var date = new Date(val);
            return String(date.getUTCFullYear() + (date.getUTCMonth() >= 6 ? 1 : 0));
        }
        """;
}

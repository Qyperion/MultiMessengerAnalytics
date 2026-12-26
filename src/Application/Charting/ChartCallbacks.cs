using BlazorECharts.Values;
using BlazorECharts.Values.Signatures;

namespace MultiMessengerAnalytics.Application.Charting;

public static class ChartCallbacks
{
    private const string Module = "js/chart-callbacks.js";

    /// <summary>The field of a data item that <see cref="TitledLines"/>, <see cref="WaterfallStep"/> and
    /// <see cref="MemberLines"/> read: its tooltip as plain-text lines, which the callback encodes.</summary>
    public const string TooltipLinesField = "tooltipLines";

    public static JsFunction<TooltipValueFormatterSignature> RegionalValue { get; } = Of<TooltipValueFormatterSignature>("regionalValue");

    public static JsFunction<TooltipFormatterSignature> CalendarDay { get; } = Of<TooltipFormatterSignature>("calendarDay");

    public static JsFunction<TooltipFormatterSignature> MonthStream { get; } = Of<TooltipFormatterSignature>("monthStream");

    public static JsFunction<TooltipFormatterSignature> MonthMessages { get; } = Of<TooltipFormatterSignature>("monthMessages");

    public static JsFunction<TooltipFormatterSignature> UtcMonthMessages { get; } = Of<TooltipFormatterSignature>("utcMonthMessages");

    public static JsFunction<TooltipFormatterSignature> WeekdayHourTooltip { get; } = Of<TooltipFormatterSignature>("weekdayHourTooltip");

    public static JsFunction<TooltipFormatterSignature> WaterfallStep { get; } = Of<TooltipFormatterSignature>("waterfallStep");

    public static JsFunction<TooltipFormatterSignature> WordPlace { get; } = Of<TooltipFormatterSignature>("wordPlace");

    public static JsFunction<TooltipFormatterSignature> PlaceInPeriod { get; } = Of<TooltipFormatterSignature>("placeInPeriod");

    public static JsFunction<TooltipFormatterSignature> MemberLines { get; } = Of<TooltipFormatterSignature>("memberLines");

    public static JsFunction<TooltipFormatterSignature> ChatTileTooltip { get; } = Of<TooltipFormatterSignature>("chatTileTooltip");

    public static JsFunction<TooltipFormatterSignature> HourShareTooltip { get; } = Of<TooltipFormatterSignature>("hourShareTooltip");

    public static JsFunction<TooltipFormatterSignature> TitledLines { get; } = Of<TooltipFormatterSignature>("titledLines");

    public static JsFunction<TooltipFormatterSignature> AxisLines { get; } = Of<TooltipFormatterSignature>("axisLines");

    public static JsFunction<ToolboxComponentOptionTooltipFormatterAlternativeSignature> ButtonTitle { get; } =
        Of<ToolboxComponentOptionTooltipFormatterAlternativeSignature>("buttonTitle");

    public static JsFunction<AxisLabelFormatterAlternativeSignature> DoublingsTick { get; } =
        Of<AxisLabelFormatterAlternativeSignature>("doublingsTick");

    public static JsFunction<AxisLabelFormatterAlternativeSignature> HourOfDayTick { get; } =
        Of<AxisLabelFormatterAlternativeSignature>("hourOfDayTick");

    public static JsFunction<AxisLabelFormatterAlternativeSignature> PercentTick { get; } =
        Of<AxisLabelFormatterAlternativeSignature>("percentTick");

    public static JsFunction<AxisLabelFormatterAlternativeSignature> DecimalTick { get; } =
        Of<AxisLabelFormatterAlternativeSignature>("decimalTick");

    public static JsFunction<AxisLabelFormatterAlternativeSignature> PlaceTick { get; } =
        Of<AxisLabelFormatterAlternativeSignature>("placeTick");

    public static JsFunction<MaxAlternativeSignature> WorstShownPlace { get; } = Of<MaxAlternativeSignature>("worstShownPlace");

    public static JsFunction<SeriesLabelFormatterAlternativeSignature> HeatCellCount { get; } =
        Of<SeriesLabelFormatterAlternativeSignature>("heatCellCount");

    public static JsFunction<SeriesLabelFormatterAlternativeSignature> CellCount { get; } =
        Of<SeriesLabelFormatterAlternativeSignature>("cellCount");

    public static JsFunction<SeriesLabelFormatterAlternativeSignature> BarTotal { get; } =
        Of<SeriesLabelFormatterAlternativeSignature>("barTotal");

    public static JsFunction<SeriesLabelFormatterAlternativeSignature> RiseLabel { get; } =
        Of<SeriesLabelFormatterAlternativeSignature>("riseLabel");

    public static JsFunction<SeriesLabelFormatterAlternativeSignature> FallLabel { get; } =
        Of<SeriesLabelFormatterAlternativeSignature>("fallLabel");

    public static JsFunction<TreemapSeriesLabelOptionFormatterAlternativeSignature> ChatTileLabel { get; } =
        Of<TreemapSeriesLabelOptionFormatterAlternativeSignature>("chatTileLabel");

    public static JsFunction<LabelLayoutAlternativeSignature> ChatTileLabelLayout { get; } =
        Of<LabelLayoutAlternativeSignature>("chatTileLabelLayout");

    public static JsFunction<TimeAxisLabelFormatterOptionAlternativeSignature> MonthOfDate { get; } =
        Of<TimeAxisLabelFormatterOptionAlternativeSignature>("monthOfDate");

    public static JsFunction<AxisLabelFormatterAlternativeSignature> AbsoluteNumber { get; } =
        Of<AxisLabelFormatterAlternativeSignature>("absoluteNumber");

    public static JsFunction<CategoryAxisLabelOptionFormatterAlternativeSignature> YearOfMonth { get; } =
        Of<CategoryAxisLabelOptionFormatterAlternativeSignature>("yearOfMonth");

    public static JsFunction<ChartEventHandlerSignature> RestartAtEnd { get; } = Of<ChartEventHandlerSignature>("restartAtEnd");

    private static JsFunction<TSignature> Of<TSignature>(string exportName) where TSignature : IJsFunctionSignature =>
        JsFunction.Module<TSignature>(Module, exportName);
}

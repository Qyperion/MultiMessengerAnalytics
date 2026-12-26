using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class WhatChangedTableComponent : ComponentBase
{
    protected const int TrendWidth = 140;
    protected const int TrendHeight = 26;
    private const double TrendPadding = 2;

    protected const string TrendColumnWidth = "160px";

    protected static string TrendViewBox { get; } = string.Create(CultureInfo.InvariantCulture, $"0 0 {TrendWidth} {TrendHeight}");

    [Parameter, EditorRequired] public IReadOnlyList<ChangedChatRow> Rows { get; set; } = [];

    [Parameter, EditorRequired] public string EmptyText { get; set; } = string.Empty;

    protected static string PercentOf(ChangedChatRow row) =>
        row.ChangePercentage is { } percentage ? NumberFormat.SignedPercentValue(percentage) : Placeholder.Missing;

    protected static string NotesOf(ChangedChatRow row) => string.Join(" · ", row.Notes);

    protected static string TrendPoints(ChangedChatRow row)
    {
        double max = row.Trend.Count == 0 ? 0 : row.Trend.Max();
        return string.Join(' ', row.Trend.Select((value, index) =>
            $"{Coordinate(XOf(index, row.Trend.Count))},{Coordinate(YOf(value, max))}"));
    }

    // The trend holds as many parts of the window before as of the window, so the window starts halfway between them.
    protected static string WindowStartX(ChangedChatRow row)
    {
        int count = row.Trend.Count;
        return Coordinate((XOf((count / 2) - 1, count) + XOf(count / 2, count)) / 2);
    }

    protected static string DrillThrough(string chatKey) => GlobalPresentationContext.DrillThrough(chatKey);

    private static double XOf(int index, int count) =>
        count <= 1 ? TrendWidth / 2.0 : TrendPadding + (index * (TrendWidth - (2 * TrendPadding)) / (count - 1));

    private static double YOf(double value, double max) =>
        TrendHeight - TrendPadding - (max > 0 ? value / max * (TrendHeight - (2 * TrendPadding)) : 0);

    private static string Coordinate(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}

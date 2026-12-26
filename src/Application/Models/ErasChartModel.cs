using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>One measure of the history as a line, with the eras as bands behind it.</summary>
/// <param name="IsCount">The measure counts whole things, so its axis steps by whole numbers.</param>
public sealed record ErasChartModel(
    string AxisName,
    bool IsPercent,
    bool IsCount,
    DateTime From,
    DateTime To,
    IReadOnlyList<ErasChartPoint> Points,
    IReadOnlyList<ErasChartBand> Bands);

/// <param name="Value">Null where the step holds too little to measure: the line breaks there.</param>
public sealed record ErasChartPoint(DateTime At, double? Value, IReadOnlyList<string> TooltipLines);

/// <param name="Level">What the measure held through the era; null where the era cannot tell.</param>
public sealed record ErasChartBand(DateTime From, DateTime To, string Label, double? Level);

public sealed record EraRow(
    int Number,
    string Period,
    string Length,
    IReadOnlyDictionary<EraDimension, string> Levels,
    string WhatChanged);

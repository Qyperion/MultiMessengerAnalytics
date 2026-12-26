namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Chips">Most used first.</param>
public sealed record SmileyChipRow(string Name, IReadOnlyList<(string Glyph, int Count)> Chips);

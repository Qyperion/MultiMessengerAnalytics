using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="TextMessages">The text messages the column's shares are of.</param>
public sealed record DetectedLanguageColumn(IReadOnlyList<DetectedLang> Languages, int TextMessages);

/// <summary>A language gets its own row where <see cref="ListedLanguage"/> names it in any column; what each column has
/// in the other languages is one <see cref="OtherName"/> row, so a column adds up to the whole.</summary>
public sealed record DetectedLanguageRows(IReadOnlyList<string> Shown, bool HasOther)
{
    public const string OtherName = "Other / undetermined";

    public static DetectedLanguageRows Of(IEnumerable<DetectedLanguageColumn> columns)
    {
        var all = columns.ToList();
        var languages = all.SelectMany(column => column.Languages).Select(detected => detected.Language).Distinct().ToList();
        var shown = languages
            .Where(language => all.Any(column => column.Languages.Any(detected =>
                detected.Language == language && ListedLanguage.Is(detected, column.TextMessages))))
            .ToList();

        return new DetectedLanguageRows(shown, shown.Count < languages.Count);
    }

    /// <summary>0..1; null where the column has no language left out of the rows.</summary>
    public double? OtherFraction(IReadOnlyList<DetectedLang> column) =>
        column.Where(detected => !Shown.Contains(detected.Language)).ToList() is { Count: > 0 } other
            ? other.Sum(detected => detected.Fraction)
            : null;
}

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Whether a detected language is named: the detector misreads a few short messages as some language, so it
/// takes both a share of the text and an amount of it (<see cref="StatisticsDisplayConstants.Languages"/>).</summary>
public static class ListedLanguage
{
    /// <param name="fraction">0..1 of the detected text.</param>
    /// <param name="textMessages">The text messages the fraction is of.</param>
    public static bool Is(double fraction, double textMessages) =>
        fraction >= StatisticsDisplayConstants.Languages.MinShownShare
        && fraction * textMessages >= StatisticsDisplayConstants.Languages.MinShownMessages;

    public static bool Is(DetectedLang language, double textMessages) => Is(language.Fraction, textMessages);
}

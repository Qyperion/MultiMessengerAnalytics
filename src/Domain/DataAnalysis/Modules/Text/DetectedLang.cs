namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <param name="Language">Full name ("English"), not an ISO code.</param>
/// <param name="Fraction">0..1.</param>
public record DetectedLang(string Language, double Fraction);

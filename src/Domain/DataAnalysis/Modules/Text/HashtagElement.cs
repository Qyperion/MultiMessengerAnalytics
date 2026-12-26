namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <param name="Hashtag">Lower-cased, without the leading "#".</param>
public sealed record HashtagElement(string Hashtag, int Count);

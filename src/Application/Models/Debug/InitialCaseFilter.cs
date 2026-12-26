using MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

namespace MultiMessengerAnalytics.Application.Models.Debug;

public enum InitialCaseFilter
{
    All,
    NotUppercase,
    Lowercase,
    NonLetter,
    Uppercase,
}

public static class InitialCaseFilterExtensions
{
    extension(InitialCaseFilter filter)
    {
        public bool Matches(string text)
        {
            var initial = text.ClassifyFirstChar();
            return filter switch
            {
                InitialCaseFilter.All => true,
                InitialCaseFilter.NotUppercase => initial != InitialCharClass.Uppercase,
                InitialCaseFilter.Uppercase => initial == InitialCharClass.Uppercase,
                InitialCaseFilter.Lowercase => initial == InitialCharClass.Lowercase,
                InitialCaseFilter.NonLetter => initial == InitialCharClass.NonLetter,
                _ => true,
            };
        }
    }
}

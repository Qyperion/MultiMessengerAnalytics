namespace MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

public enum InitialCharClass
{
    Uppercase,
    Lowercase,
    NonLetter,
}

public static class InitialCase
{
    extension(string text)
    {
        public InitialCharClass ClassifyFirstChar()
        {
            if (string.IsNullOrEmpty(text))
                return InitialCharClass.NonLetter;

            var first = text[0];
            if (char.IsUpper(first))
                return InitialCharClass.Uppercase;
            if (char.IsLower(first))
                return InitialCharClass.Lowercase;

            return InitialCharClass.NonLetter;
        }
    }
}

public sealed record CaseBreakdown(int Uppercase, int Lowercase, int NonLetter)
{
    public static readonly CaseBreakdown Empty = new(0, 0, 0);

    public int NotUppercase => Lowercase + NonLetter;

    public double UppercasePercentOfLetters =>
        (Uppercase + Lowercase) == 0 ? 0 : 100.0 * Uppercase / (Uppercase + Lowercase);

    public static CaseBreakdown From(IEnumerable<string> texts)
    {
        int uppercase = 0, lowercase = 0, nonLetter = 0;
        foreach (var text in texts)
        {
            switch (text.ClassifyFirstChar())
            {
                case InitialCharClass.Uppercase: uppercase++; break;
                case InitialCharClass.Lowercase: lowercase++; break;
                default: nonLetter++; break;
            }
        }

        return new CaseBreakdown(uppercase, lowercase, nonLetter);
    }
}

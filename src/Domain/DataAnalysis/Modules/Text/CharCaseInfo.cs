namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public record CharCaseInfo
{
    public CharCaseInfo(int uppercaseCharsCount, int lowercaseCharsCount)
    {
        UppercaseCharsCount = uppercaseCharsCount;
        LowercaseCharsCount = lowercaseCharsCount;
    }

    public int UppercaseCharsCount { get; }
    public int LowercaseCharsCount { get; }
    /// <summary>Null where no letter was counted.</summary>
    public double? UppercaseCharsRatio =>
        (UppercaseCharsCount + LowercaseCharsCount) == 0
            ? null
            : (double)UppercaseCharsCount / (UppercaseCharsCount + LowercaseCharsCount);
}

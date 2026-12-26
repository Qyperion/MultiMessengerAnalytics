namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record QuestionUserResult
{
    public required string UserId { get; init; }
    public int QuestionsAsked { get; init; }

    /// <summary>Next cross-author message within the answer window.</summary>
    public int AnswersGiven { get; init; }

    public int ReplyAnswersGiven { get; init; }
}

public sealed record MonthlyQuestionPoint
{
    public int Year { get; init; }
    public int Month { get; init; }
    public int Count { get; init; }
}

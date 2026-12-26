using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>The private view reports the time-window "answered"; groups report the reply-graph count, free of the
/// over-count from the next message of an unrelated thread.</summary>
public sealed class DialogQuestionStatistics
{
    public int TotalQuestions { get; }
    public double AnsweredPercentage { get; }
    public double ReplyAnsweredPercentage { get; }

    public IReadOnlyList<QuestionUserResult> UsersResults { get; } = [];
    public IReadOnlyList<MonthlyQuestionPoint> MonthlyQuestions { get; } = [];

    /// <summary>Inside the pipeline the internal overload reuses the dialog's reply graph.</summary>
    public DialogQuestionStatistics(
        IReadOnlyList<Message> orderedMessages,
        IReadOnlyCollection<User> users,
        TimeSpan answerWindow)
        : this(new ReplyGraph(orderedMessages), users, answerWindow)
    {
    }

    /// <param name="replies">Over the chronological messages.</param>
    internal DialogQuestionStatistics(ReplyGraph replies, IReadOnlyCollection<User> users, TimeSpan answerWindow)
    {
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(users);

        var orderedMessages = replies.Messages;
        if (orderedMessages.IsEmpty())
            return;

        var tally = CountQuestions(orderedMessages, answerWindow);
        var (replyAnswered, replyAnswers) = CountReplyAnswers(replies, users.ToAttributableUserIdSet(), tally.Questions);

        TotalQuestions = tally.Total;
        AnsweredPercentage = PercentageShares.Of(tally.Answered, tally.Total);
        ReplyAnsweredPercentage = PercentageShares.Of(replyAnswered, tally.Total);
        UsersResults = BuildUsersResults(users, tally, replyAnswers);
        MonthlyQuestions = BuildMonthly(tally.Monthly);
    }

    // Only messages with an author: a line with none is neither a question nor its answer, and never stands between them.
    private static QuestionTally CountQuestions(IReadOnlyList<Message> orderedMessages, TimeSpan answerWindow)
    {
        var tally = new QuestionTally();
        Message? openQuestion = null;

        foreach (var message in orderedMessages)
        {
            if (!message.IsAuthored)
                continue;

            if (openQuestion is not null && IsAnswer(openQuestion, message, answerWindow))
            {
                tally.Answered++;
                tally.Answers.Increment(message.FromId);
            }

            openQuestion = null;
            if (message.IsForwarded || !MessageTextRules.IsQuestion(message.Text))
                continue;

            tally.Total++;
            tally.Asked.Increment(message.FromId);
            tally.Questions.Add(message);
            tally.Monthly.Increment((message.Date.Year, message.Date.Month));
            openQuestion = message;
        }

        return tally;
    }

    private static List<QuestionUserResult> BuildUsersResults(
        IReadOnlyCollection<User> users, QuestionTally tally, Dictionary<string, int> replyAnswers) =>
        users
            .Select(user => new QuestionUserResult
            {
                UserId = user.Id,
                QuestionsAsked = tally.Asked.GetValueOrDefault(user.Id),
                AnswersGiven = tally.Answers.GetValueOrDefault(user.Id),
                ReplyAnswersGiven = replyAnswers.GetValueOrDefault(user.Id),
            })
            .OrderByDescending(r => r.QuestionsAsked)
            .ToList();

    private static List<MonthlyQuestionPoint> BuildMonthly(Dictionary<(int Year, int Month), int> monthly) =>
        monthly
            .OrderBy(kv => kv.Key.Year).ThenBy(kv => kv.Key.Month)
            .Select(kv => new MonthlyQuestionPoint
            {
                Year = kv.Key.Year,
                Month = kv.Key.Month,
                Count = kv.Value,
            })
            .ToList();

    // Not read off InteractionNetworkStatistics, so both can build in the same wave.
    private static (int AnsweredQuestions, Dictionary<string, int> AnswersByUser) CountReplyAnswers(
        ReplyGraph replies, IReadOnlySet<string> participantIds, IReadOnlySet<Message> questions)
    {
        var answersByUser = new Dictionary<string, int>();
        if (questions.Count == 0)
            return (0, answersByUser);

        // The graph credits one message per id, so a question's id stands for it from here on.
        var answeredQuestionIds = new HashSet<string>(StringComparer.Ordinal);
        var creditedPairs = new HashSet<(string QuestionId, string Answerer)>();

        foreach (var message in replies.Messages)
        {
            if (!replies.TryGetRepliedMessage(message, participantIds, out var question) || !questions.Contains(question))
                continue;

            answeredQuestionIds.Add(question.MessageId);
            if (creditedPairs.Add((question.MessageId, message.FromId)))
                answersByUser.Increment(message.FromId);
        }

        return (answeredQuestionIds.Count, answersByUser);
    }

    private static bool IsAnswer(Message question, Message next, TimeSpan answerWindow) =>
        !string.Equals(question.FromId, next.FromId, StringComparison.Ordinal)
        && next.Date - question.Date < answerWindow;

    private sealed class QuestionTally
    {
        public Dictionary<string, int> Asked { get; } = [];
        public Dictionary<string, int> Answers { get; } = [];
        public Dictionary<(int Year, int Month), int> Monthly { get; } = [];
        public HashSet<Message> Questions { get; } = new(ReferenceEqualityComparer.Instance);
        public int Total { get; set; }
        public int Answered { get; set; }
    }
}

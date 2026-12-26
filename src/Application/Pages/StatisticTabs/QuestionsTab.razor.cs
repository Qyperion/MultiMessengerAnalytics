using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class QuestionsTabComponent : StatisticsTabBase
{
    protected DialogQuestionStatistics Questions => Statistics.Questions;

    protected bool HasData => Questions.TotalQuestions > 0;

    /// <summary>A group's answers are reply links; a private chat's come from who wrote next, so one person alone has
    /// none.</summary>
    protected bool ShowsAnswers => IsGroup ? TellsReplies : !HasOneParticipant;

    protected string? AnsweredNote => IsGroup ? ReplyLinksNote : null;

    protected string UsersCardTitle => ShowsAnswers ? "Who asks & who answers" : "Questions by member";

    protected string TotalQuestionsText => NumberFormat.Integer(Questions.TotalQuestions);

    // A group reports the precise reply-graph "answered"; the private (N=2) view keeps the time-window approximation.
    protected string AnsweredPercentageText =>
        NumberFormat.PercentValue(IsGroup ? Questions.ReplyAnsweredPercentage : Questions.AnsweredPercentage);

    protected string AnsweredCardTitle => IsGroup ? "Answered" : "Answered by the other person";

    protected MetricKey AnsweredMetric => IsGroup ? MetricKey.AnsweredInGroup : MetricKey.AnsweredByOtherPerson;

    protected string AnswersGivenExplanation => IsGroup
        ? "“Answers given” counts the other participants' questions a member answered with a direct reply."
        : "“Answers given” counts the other participant's questions a user replied to as the next message within the session window.";

    // A group's per-member table soon outgrows the chart beside it, so a group stacks the two cards; one person has no
    // table to stand beside.
    private bool StacksCards => IsGroup || HasOneParticipant;

    protected int CardSpan => StacksCards ? StatisticsDisplayConstants.GridSpans.FullRow : StatisticsDisplayConstants.GridSpans.HalfRow;

    protected string? CardRowClass => StacksCards ? null : "equal-height-row";

    protected int MonthlyChartHeight => StacksCards ? ChartHeights.FullWidth : ChartHeights.Half;

    protected string QuestionRateText => RateTextOf(AllUsersStatistics);

    private static string RateTextOf(UserMessagesStatistics stats) =>
        stats.QuestionStatistics.QuestionsPercentage is { } rate ? NumberFormat.PercentValue(rate) : Placeholder.Missing;

    protected IReadOnlyList<QuestionUserRow> UserRows => GetOrCompute(nameof(UserRows), BuildUserRows);
    protected IReadOnlyList<DateViewModel> MonthlyQuestions => GetOrCompute(nameof(MonthlyQuestions), BuildMonthlyQuestions);
    protected bool HasMonthly => MonthlyQuestions.Count > 1;

    protected ApexChartOptions<DateViewModel> MonthlyChartOptions =>
        GetOrCompute(nameof(MonthlyChartOptions), CreateMonthlyChartOptions);

    private ApexChartOptions<DateViewModel> CreateMonthlyChartOptions()
    {
        var options = CreateChartOptions<DateViewModel>(
            colors: [SeriesColorsPalette.WholeConversation],
            yAxisTitle: "Questions",
            xAxisTitle: "Month");
        UseSparsePeriodLabels(options, MonthlyQuestions.Count, ActivityChartGrouping.Month, halfWidth: true);
        return MarkPartialPeriods(options, MonthlyPartialPeriodMarks);
    }

    protected PartialPeriodMarks MonthlyPartialPeriodMarks => GetOrCompute(nameof(MonthlyPartialPeriodMarks), () =>
        MonthlyPartialPeriods(QuestionMonths.Select(month => month.Month)));

    private IReadOnlyList<(DateTime Month, MonthlyQuestionPoint? Point)> QuestionMonths =>
        GetOrCompute(nameof(QuestionMonths), () => ShownPeriod.StepsOf(
            MonthAxis.Fill(Questions.MonthlyQuestions, point => (point.Year, point.Month), AllUsersStatistics.DateStatistics.LastMessageDate),
            month => month.Month));

    private IReadOnlyList<QuestionUserRow> BuildUserRows()
    {
        var resultsById = Questions.UsersResults.ToDictionary(r => r.UserId, StringComparer.Ordinal);

        var rows = UsersStatistics
            .Select(stats =>
            {
                var userId = ResolveMemberId(stats);
                resultsById.TryGetValue(userId, out var result);
                var answersGiven = result is null ? 0 : IsGroup ? result.ReplyAnswersGiven : result.AnswersGiven;
                return new QuestionUserRow(
                    userId,
                    ResolveMemberName(stats),
                    ColorOfMember(userId),
                    result?.QuestionsAsked ?? stats.QuestionStatistics.QuestionsCount,
                    RateTextOf(stats),
                    answersGiven);
            });
        return InMemberOrder(rows.OrderByDescending(row => row.QuestionsAsked), row => row.UserId);
    }

    private List<DateViewModel> BuildMonthlyQuestions()
    {
        return QuestionMonths
            .Select(month => new DateViewModel
            {
                Name = PeriodLabel.Month(month.Month),
                Value = month.Point?.Count ?? 0,
            })
            .ToList();
    }

    protected sealed record QuestionUserRow(
        string UserId,
        string Username,
        string Color,
        int QuestionsAsked,
        string QuestionsPercentageText,
        int AnswersGiven);
}

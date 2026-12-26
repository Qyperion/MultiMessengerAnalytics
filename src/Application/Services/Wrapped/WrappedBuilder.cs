using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Wrapped;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

/// <summary>A year runs by the day boundary: New Year's night before the boundary hour is the old year's.</summary>
public sealed class WrappedBuilder : IWrappedBuilder
{
    public WrappedYearData Build(
        DialogAnalysisResult history, DialogAnalysisResult? yearSlice, string ownerUserId, string recipientName, int year,
        bool showCommonWords = false)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentException.ThrowIfNullOrEmpty(ownerUserId);

        var dayBoundary = history.Configuration.DayBoundary;
        var messagesPerYear = history.AuthoredMessages
            .CountBy(message => dayBoundary.DayOf(message.Date).Year)
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        var availableYears = messagesPerYear.Keys.OrderDescending().ToList();

        if (yearSlice is null)
        {
            var owner = WrappedSliceReader.SilentPerson(ownerUserId, history.Users, isOwner: true);
            return WrappedYearData.Empty(year, recipientName, availableYears, owner);
        }

        var data = new WrappedSliceReader(yearSlice, history.Users, ownerUserId, year, showCommonWords).Read(recipientName);
        var firstDay = dayBoundary.DayOf(history.AuthoredMessages.Min(message => message.Date));
        return data with
        {
            AvailableYears = availableYears,
            IsBotDialog = history.IsBotDialog,
            PreviousYear = BuildPreviousYear(history, messagesPerYear, year, firstDay),
            Milestones = BuildMilestones(yearSlice, messagesPerYear, year, firstDay),
            WordsOfTheYears = BuildWordsOfTheYears(history, year, showCommonWords),
        };
    }

    private static WrappedPreviousYear? BuildPreviousYear(
        DialogAnalysisResult history, IReadOnlyDictionary<int, int> messagesPerYear, int year, DateTime firstDay)
    {
        int previousYear = year - 1;
        int previousMessages = messagesPerYear.GetValueOrDefault(previousYear);
        if (previousMessages == 0)
            return null;

        var dayBoundary = history.Configuration.DayBoundary;
        int difference = messagesPerYear.GetValueOrDefault(year) - previousMessages;
        return new WrappedPreviousYear
        {
            Year = previousYear,
            Messages = previousMessages,
            MonthlyMessages = WrappedFacts.MonthlyCounts(
                history.AuthoredMessages.Where(message => dayBoundary.DayOf(message.Date).Year == previousYear), previousYear),
            ChangePercentage = 100.0 * difference / previousMessages,
            CoveredFrom = CoveredFrom(previousYear, firstDay),
        };
    }

    private static DateTime? CoveredFrom(int year, DateTime firstDay) =>
        firstDay.Year == year && firstDay > new DateTime(year, 1, 1) ? firstDay : null;

    private static WrappedMilestones BuildMilestones(
        DialogAnalysisResult yearSlice, IReadOnlyDictionary<int, int> messagesPerYear, int year, DateTime firstDay)
    {
        int firstYear = messagesPerYear.Keys.Min();
        int messagesBefore = messagesPerYear.Where(entry => entry.Key < year).Sum(entry => entry.Value);
        int? milestone = CrossedMilestone(messagesBefore, messagesBefore + yearSlice.AuthoredMessagesCount);

        DateTime? milestoneDay = null;
        if (milestone is { } reached)
        {
            var reachingMessage = yearSlice.AuthoredMessages.InSentOrder().ElementAt(reached - messagesBefore - 1);
            milestoneDay = yearSlice.Configuration.DayBoundary.DayOf(reachingMessage.Date);
        }

        return new WrappedMilestones
        {
            FirstDay = firstDay,
            YearNumber = year - firstYear + 1,
            Milestone = milestone,
            MilestoneDay = milestoneDay,
            Years = Enumerable.Range(firstYear, year - firstYear + 1)
                .Select(historyYear => new WrappedYearTotal(historyYear, messagesPerYear.GetValueOrDefault(historyYear)))
                .ToList(),
        };
    }

    private static int? CrossedMilestone(int messagesBefore, int messagesAfter)
    {
        foreach (int step in (ReadOnlySpan<int>)[StatisticsDisplayConstants.Wrapped.MajorMilestoneStepMessages, StatisticsDisplayConstants.Wrapped.MilestoneStepMessages])
        {
            int largestReached = messagesAfter / step * step;
            if (largestReached > messagesBefore)
                return largestReached;
        }

        return null;
    }

    private static List<WrappedYearWord> BuildWordsOfTheYears(DialogAnalysisResult history, int year, bool showCommonWords) =>
        history.WholeDialogStatistics.WordsByYear.ByYear
            .Where(yearlyWords => yearlyWords.Year <= year)
            .SelectMany(yearlyWords => yearlyWords.TopWords.WhereShown(showCommonWords, history.CommonWords).Take(1)
                .Where(word => word.Count >= StatisticsDisplayConstants.Highlights.MinUsesForTopWord)
                .Select(word => new WrappedYearWord(yearlyWords.Year, word.Word)))
            .ToList();
}

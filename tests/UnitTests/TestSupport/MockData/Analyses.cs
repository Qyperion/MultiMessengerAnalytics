using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class Analyses
{
    /// <param name="serviceMessages">Off by default, unlike <see cref="GroupConversation.Build"/>.</param>
    public static DialogAnalysisResult Group(
        int userCount, bool serviceMessages = false, bool mentions = false, bool membershipEvents = false, bool reactors = false)
    {
        var (messages, users) = GroupConversation.Build(userCount, serviceMessages, mentions, membershipEvents, reactors);
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    public static DialogAnalysisResult Private()
    {
        var (messages, users) = CharacterizationDialog.Build();
        return PrivateChat("p", "Private", messages, users);
    }

    public static DialogAnalysisResult PrivateChat(
        string targetDialogId, string targetDialogName, IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users) =>
        new(targetDialogId, targetDialogName, messages, users, new StatisticsConfiguration(), DialogKind.Private);

    /// <summary>A group holding only two service messages, so no participant forms a scope.</summary>
    public static DialogAnalysisResult DegenerateGroup()
    {
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        List<Message> messages = [TestMessages.Service("s1", start), TestMessages.Service("s2", start.AddMinutes(5))];
        return new DialogAnalysisResult("d", "Degenerate", messages, [], new StatisticsConfiguration(), DialogKind.Group);
    }

    public static List<UserMessagesStatistics> UsersStatistics(
        IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users, DayBoundary? dayBoundary = null) =>
        UsersStatistics(Context(messages, users, dayBoundary));

    public static HighlightsStatistics Highlights(
        IReadOnlyList<Message> messages, IReadOnlyCollection<User> users, DayBoundary? dayBoundary = null)
    {
        var boundary = dayBoundary ?? DayBoundary.Default;
        var context = Context(messages, users, boundary);
        var usersStatistics = UsersStatistics(context);
        return new HighlightsStatistics(
            context.AggregateScope.AllMessages, users, usersStatistics,
            new DialogSessionStatistics(messages, context.Configuration),
            AnalysisModules.Monologues(messages, users, context.Configuration),
            usersStatistics[0].WordsStatistics,
            usersStatistics[0].DateStatistics,
            new ActiveAuthorsTimeline(messages, boundary),
            boundary);
    }

    private static DialogAnalysisContext Context(
        IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users, DayBoundary? dayBoundary) =>
        DialogAnalysisContext.Build(
            messages, users, new StatisticsConfiguration { DayBoundary = dayBoundary ?? DayBoundary.Default });

    private static List<UserMessagesStatistics> UsersStatistics(DialogAnalysisContext context) =>
        [.. context.UserScopes.Select(scope => UserMessagesStatistics.FromScope(scope, context))];

    /// <summary>An author listed twice writes twice.</summary>
    public static DialogAnalysisResult OneMessagePerAuthor(DialogKind kind, params string[] authorIds)
    {
        var users = TestUsers.Named([.. authorIds.Distinct()]);
        var date = new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = authorIds
            .Select((authorId, index) => TestMessages.Text(
                (index + 1).ToString(CultureInfo.InvariantCulture), authorId, date.AddMinutes(index), "hello there"))
            .ToList();

        return new DialogAnalysisResult("id", "Conversation", messages, users, new StatisticsConfiguration(), kind);
    }
}

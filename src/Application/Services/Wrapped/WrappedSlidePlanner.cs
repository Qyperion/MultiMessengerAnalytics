using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Wrapped;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

/// <summary>A fact below its floor gets no slide, and a section left without slides is not in the deck.</summary>
public static partial class WrappedSlidePlanner
{
    private enum Side
    {
        Owner,
        Partner,
    }

    public static IReadOnlyList<WrappedSlideData> Plan(WrappedYearData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        return [.. (data.Kind == DialogKind.Group ? GroupDeck(data) : PrivateDeck(data)).OfType<WrappedSlideData>()];
    }

    private static IEnumerable<WrappedSlideData?> PrivateDeck(WrappedYearData data) =>
    [
        Cover(data),
        .. In(WrappedSection.YourYear,
            BetweenYou(data), Shape(data), YearVsLast(data), FirstMessage(data), BiggestDay(data),
            LongestConversation(data), PhotoDay(data), LateNight(data), WhenYouTalk(data)),
        .. In(WrappedSection.YouTwo, WhoLeads(data), RepliesFaster(data), GoodMorning(data), Reactions(data)),
        .. In(WrappedSection.Words, Words(data), WordsOfTheYears(data), LongestMessage(data), CornerOfTheInternet(data)),
        .. In(WrappedSection.Finale, Calls(data), LittleThings(data), Milestones(data), Poster(data)),
    ];

    private static IEnumerable<WrappedSlideData?> GroupDeck(WrappedYearData data) =>
    [
        Cover(data),
        .. In(WrappedSection.TheGroup,
            GroupYear(data), Podium(data), GroupBiggestDay(data), MessageOfTheYear(data), WhenGroupTalks(data),
            GroupWord(data)),
        .. YouInTheGroup(data),
        .. In(WrappedSection.Finale, Poster(data)),
    ];

    // A handful of the owner's messages would dress up a place, a replier and a word as facts.
    private static IEnumerable<WrappedSlideData> YouInTheGroup(WrappedYearData data) =>
        data.InGroup is { } inGroup && data.Owner.Messages >= OwnerInGroup.MinMessages
            ? In(WrappedSection.You, YourPlace(data, inGroup), WhoYouTalkedWith(data, inGroup), YourWords(data))
            : [];

    private static IEnumerable<WrappedSlideData> In(WrappedSection section, params WrappedSlideData?[] slides) =>
        slides.OfType<WrappedSlideData>().Select(slide => slide with { Section = section });

    private static WrappedSlideData Slide(WrappedSlideKind kind, WrappedYearData data, string eyebrow, WrappedText headline) =>
        new() { Kind = kind, Data = data, Eyebrow = eyebrow, Headline = headline };

    private static WrappedSlideData Cover(WrappedYearData data)
    {
        var cover = data.Kind == DialogKind.Group
            ? Slide(WrappedSlideKind.Cover, data, "Your year in the group", data.RecipientName) with { Lead = GroupCoverLead(data) }
            : Slide(WrappedSlideKind.Cover, data, $"Your year in {data.MessengerName}", Owner(WrappedPerson.OwnerLabel) + " & " + Partner(PartnerName(data))) with
            {
                Lead = Join(" · ",
                [
                    Counted(data.TotalMessages, "message"),
                    Counted(data.PersonalCalendar.DaysWithMessages, "day") + " in touch",
                    data.SessionsCount > 0 ? Counted(data.SessionsCount, "conversation") : null,
                ]),
            };
        return cover with { PeakMonth = BusiestMonth(data.MonthlyMessages) };
    }

    private static WrappedText GroupCoverLead(WrappedYearData data)
    {
        int joined = data.InGroup?.SessionsWithOwner ?? 0;
        return Join(" · ",
        [
            "The group wrote " + Counted(data.TotalMessages, "message"),
            Counted(data.People.Count(person => person.Messages > 0), "member") + " spoke",
            joined > 0 ? "you joined " + Counted(joined, "conversation") : null,
        ]);
    }

    private static WrappedText BusiestMonthLead(WrappedYearData data, int busiest)
    {
        var months = data.MonthlyMessages;

        // In the year the chat began, its first month is the first one with messages.
        int beforeTheChat = data.Milestones?.FirstDay.Year == data.Year ? months.TakeWhile(count => count == 0).Count() : 0;
        int monthsBefore = busiest - beforeTheChat;
        int messagesBefore = months.Take(busiest).Sum();
        WrappedText lead = Strong(NumberFormat.Quantity(months[busiest], "message"));
        if (monthsBefore >= 2 && messagesBefore > 0 && months[busiest] > messagesBefore)
            lead += $" — more than the first {NumberFormat.InWords(monthsBefore)} months together";

        return lead;
    }

    /// <summary>Tells of the year's longest conversation too, when it fell on that day.</summary>
    private static WrappedText BiggestDayLead(WrappedYearData data, WrappedDay day)
    {
        WrappedText lead = Strong(NumberFormat.Quantity(day.Messages, "message"));
        if (LongestTalk(data) is { } longest && longest.Day == day.Day)
            lead += " and the year’s longest conversation — " + Strong(SpelledOut(longest.Duration)) + ", " +
                    NumberFormat.Quantity(longest.Messages, "message");

        return lead;
    }

    // A session nobody answered in is no conversation.
    private static WrappedSession? LongestTalk(WrappedYearData data) =>
        data.LongestSession is { AuthorsCount: >= MinConversationAuthors } longest ? longest : null;

    private static bool HasOwnWords(WrappedPerson person) =>
        person.TopWords is [{ Count: >= StatisticsDisplayConstants.Highlights.MinUsesForTopWord }, ..] && person.TopWords.Count >= MinTopWordsEach;
}

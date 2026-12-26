using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Wrapped;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

public static partial class WrappedSlidePlanner
{
    private static WrappedSlideData? GroupYear(WrappedYearData data)
    {
        if (BusiestMonth(data.MonthlyMessages) is not { } busiest)
            return null;

        return Slide(WrappedSlideKind.GroupYear, data, "The group’s year", Peak(MonthName(data.Year, busiest)) + " was the busiest month") with
        {
            Lead = BusiestMonthLead(data, busiest),
            PeakMonth = busiest,
        };
    }

    private static WrappedSlideData? Podium(WrappedYearData data)
    {
        if (data.People.Count(person => person.Messages > 0) < MinPodiumAuthors)
            return null;

        var leader = data.People[0];
        WrappedText headline = ShareInWords(leader.Share) is { } share
            ? Subject(data, leader.UserId, leader.Name) + $" wrote {share} of the messages"
            : Leaders(data) + " led the group";
        bool ownerOnThePodium = data.People.Take(PodiumPlaces).Any(person => person.IsOwner);
        return Slide(WrappedSlideKind.Podium, data, $"The podium of {data.Year}", headline) with
        {
            Chips = data.InGroup is { } inGroup && data.Owner.Messages > 0 && !ownerOnThePodium
                ? [Owner("you") + " · " + Strong(NumberFormat.Ordinal(inGroup.OwnerRank)) + $" of {NumberFormat.Integer(inGroup.AuthorsCount)} · " + Counted(data.Owner.Messages, "message")]
                : [],
        };
    }

    private static WrappedText Leaders(WrappedYearData data)
    {
        var leaders = data.People.TakeWhile(person => person.Messages == data.People[0].Messages).ToList();
        return leaders switch
        {
            [var only] => Subject(data, only.UserId, only.Name),
            [var first, var second] => Subject(data, first.UserId, first.Name) + " and " + Person(data, second.UserId, second.Name),
            _ => $"{NumberFormat.InWordsCapitalized(leaders.Count)} members",
        };
    }

    private static WrappedSlideData? GroupBiggestDay(WrappedYearData data)
    {
        if (data.Calendar.BiggestDay is not { } day)
            return null;

        return Slide(WrappedSlideKind.GroupBiggestDay, data, "The group’s biggest day", PeriodLabel.DayAndMonth(day.Day)) with
        {
            Lead = BiggestDayLead(data, day),
            Chips = data.OwnerCalendar?.Days.FirstOrDefault(own => own.Day == day.Day) is { } ownDay
                ? [Owner("you") + " · " + Counted(ownDay.Messages, "message") + " that day"]
                : [],
        };
    }

    // Replies say more than reactions, which a tap leaves.
    private static WrappedSlideData? MessageOfTheYear(WrappedYearData data)
    {
        if (data.InGroup?.MostRepliedMessage is { Count: >= MinMessageOfTheYearReplies } replied)
            return MessageOfTheYear(data, replied, "replies", NumberFormat.Quantity(replied.Count, "reply", "replies"));

        if (data.InGroup?.MostReactedMessage is { Count: >= MinMessageOfTheYearReactions } reacted)
            return MessageOfTheYear(data, reacted, "reactions", NumberFormat.Quantity(reacted.Count, "reaction"));

        return null;
    }

    private static WrappedSlideData MessageOfTheYear(WrappedYearData data, WrappedMessage message, string measure, string count)
    {
        var author = message.UserId == data.Owner.UserId ? Owner("Your") : Named(data, message.UserId, message.Name) + "’s";
        return Slide(WrappedSlideKind.MessageOfTheYear, data, "Message of the year", author + $" message got the most {measure}") with
        {
            Lead = Strong(count) + $" on {PeriodLabel.DayAndMonth(message.Day)}.",
            Message = message,
        };
    }

    private static WrappedSlideData? WhenGroupTalks(WrappedYearData data)
    {
        if (data.TotalMessages < MinClockMessages || PeakHour(data.HourlyMessages) is not { } group)
            return null;

        WrappedText headline = PeakHour(data.Owner) switch
        {
            null => "The group writes most at " + Peak(ClockFormat.Hour(group)),
            { } hour when hour == group => "You and the group both write most at " + Peak(ClockFormat.Hour(group)),
            { } hour when PartOfDay(hour) == PartOfDay(group) => Peak(Capitalized(PartOfDay(group))) + " for the group and for you",
            { } hour => Peak(Capitalized(PartOfDay(group))) + " for the group, " + Owner(PartOfDay(hour)) + " for you",
        };
        return Slide(WrappedSlideKind.WhenGroupTalks, data, "When the group talks", headline) with
        {
            Lead = data.BusiestWeekday is { } weekday ? "The group’s busiest weekday is " + Strong(WeekdayLabel.Full(weekday)) + "." : null,
        };
    }

    private static WrappedSlideData? GroupWord(WrappedYearData data)
    {
        if (data.TotalMessages < MinWordYearMessages || data.WordOfTheYear is not { } word)
            return null;

        WrappedText lead = Counted(word.Count, "time") + " — the group’s most used word";
        if (data.TopEmoji is { } emoji)
            lead += ". And " + Strong(emoji.Emoji) + $" — {NumberFormat.Quantity(emoji.Count, "time")}";

        return Slide(WrappedSlideKind.GroupWord, data, $"The group’s word of {data.Year}", Quoted(Peak(word.Word))) with
        {
            Lead = lead + ".",
        };
    }

    private static WrappedSlideData YourPlace(WrappedYearData data, WrappedGroupYear inGroup) =>
        Slide(WrappedSlideKind.YourPlace, data, "Your place in it", WhatTheOwnerStandsOutBy(data, inGroup)) with
        {
            Chips =
            [
                Strong(NumberFormat.Ordinal(inGroup.OwnerRank)) + $" of {NumberFormat.Integer(inGroup.AuthorsCount)} by messages",
                Strong(NumberFormat.Percent(data.Owner.Share)) + " of the group’s messages",
            ],
            Tiles = OwnerInGroupFacts(data, inGroup).OfType<WrappedTile>().Take(MaxLittleThings).ToList(),
        };

    // At the headline's floors and in its order, so the fact it names always has its tile.
    private static IEnumerable<WrappedTile?> OwnerInGroupFacts(WrappedYearData data, WrappedGroupYear inGroup)
    {
        yield return new WrappedTile("Your messages", NumberFormat.Integer(data.Owner.Messages), NumberFormat.Quantity(data.Owner.Words, "word"), WrappedTone.Owner);

        if (LongerThanTheGroup(data) is { } style)
            yield return new WrappedTile("Characters a message", NumberFormat.Integer(style.OwnerMeanMessageLength), $"the group: {NumberFormat.Integer(style.RestOfTheGroupMeanMessageLength)}", WrappedTone.Owner);

        if (inGroup.RepliesReceived >= MinRepliesToTheOwner)
            yield return new WrappedTile("Replies to you", NumberFormat.Integer(inGroup.RepliesReceived), $"from {NumberFormat.Quantity(inGroup.Repliers.Count, "member")}", WrappedTone.Owner);

        if (OwnerStreak(data) is { } streak)
            yield return new WrappedTile("Days in a row", NumberFormat.Integer(streak.PeriodDuration), $"from {PeriodLabel.DayAndMonth(streak.StartOfPeriod)}", WrappedTone.Owner);

        if (inGroup.SessionsWithOwner > 0)
            yield return new WrappedTile("Conversations", NumberFormat.Integer(inGroup.SessionsWithOwner), $"of {NumberFormat.Integer(data.SessionsCount)} the group had");
    }

    private static StyleComparisonData? LongerThanTheGroup(WrappedYearData data) =>
        data.StyleComparison is { RestOfTheGroupMeanMessageLength: > 0 } style
        && style.OwnerMeanMessageLength / style.RestOfTheGroupMeanMessageLength >= LongerThanTheGroupRatio
            ? style
            : null;

    private static TimePeriod? OwnerStreak(WrappedYearData data) =>
        data.OwnerCalendar?.LongestStreak is { PeriodDuration: >= MinOwnerStreakDays } streak ? streak : null;

    private static WrappedText WhatTheOwnerStandsOutBy(WrappedYearData data, WrappedGroupYear inGroup)
    {
        if (LongerThanTheGroup(data) is { } style)
            return "Your messages were " + Owner($"{NumberFormat.Factor(style.OwnerMeanMessageLength / style.RestOfTheGroupMeanMessageLength)} longer") + " than the group’s";

        if (inGroup.RepliesReceived >= MinRepliesToTheOwner)
            return "The group answered you " + Owner(NumberFormat.Quantity(inGroup.RepliesReceived, "time"));

        if (OwnerStreak(data) is { } streak)
            return "You wrote " + Owner(NumberFormat.Quantity(streak.PeriodDuration, "day")) + " in a row";

        if (inGroup is { OwnerRank: 1, OwnerIsTied: false })
            return "You were the group’s " + Owner("most active member");

        if (inGroup is { OwnerRank: <= PodiumPlaces, OwnerIsTied: false })
            return "You were the group’s " + Owner($"{NumberFormat.Ordinal(inGroup.OwnerRank)} most active member");

        if (inGroup.OwnerRank <= (int)Math.Ceiling(inGroup.AuthorsCount * TopAuthorsShare))
            return "You were in the group’s " + Owner("top quarter");

        return Owner(NumberFormat.Quantity(data.Owner.Messages, "message")) + " from you";
    }

    private static WrappedSlideData? WhoYouTalkedWith(WrappedYearData data, WrappedGroupYear inGroup)
    {
        if (inGroup.TopReplier is not { } replier)
            return null;

        var headline = Named(data, replier.UserId, replier.Name) + $" replied to you most — {NumberFormat.Quantity(replier.Count, "time")}";
        WrappedText lead = Counted(inGroup.RepliesReceived, "reply", "replies") + " to you from " + Counted(inGroup.Repliers.Count, "member");
        if (inGroup.RepliesSent > 0)
            lead += ", and " + Owner("you") + " replied " + Counted(inGroup.RepliesSent, "time");

        return Slide(WrappedSlideKind.WhoYouTalkedWith, data, "Who you talked with", headline) with { Lead = lead + "." };
    }

    private static WrappedSlideData? YourWords(WrappedYearData data)
    {
        if (!HasOwnWords(data.Owner))
            return null;

        string mine = data.Owner.TopWords[0].Word;
        WrappedText headline = data.WordOfTheYear?.Word switch
        {
            { } group when group == mine => "You and the group both said " + Quoted(Peak(mine)) + " the most",
            { } group => "Your word was " + Quoted(Owner(mine)) + ", the group’s — " + Quoted(Peak(group)),
            null => "Your word was " + Quoted(Owner(mine)),
        };
        return Slide(WrappedSlideKind.YourWords, data, "Your words", headline);
    }
}

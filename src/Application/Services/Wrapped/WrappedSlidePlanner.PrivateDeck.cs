using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Wrapped;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

public static partial class WrappedSlidePlanner
{
    private const string HistoryBegan = "when the chat began";

    // A longest message barely longer than its author's usual ones is not worth measuring in them.
    private const double MinUsualMessagesInTheLongest = 2;

    private static readonly TurnWords ConversationTurns = new(
        First: new("starts it", "start it"),
        Last: new("has the last word", "have the last word"),
        LastAfterTheOther: new("has the last word", "have the last word"),
        Both: new("starts it and has the last word", "start it and have the last word"),
        Alone: "usually ");

    private static readonly TurnWords DayTurns = new(
        First: new("opens the day", "open the day"),
        Last: new("closes the day", "close the day"),
        LastAfterTheOther: new("closes it", "close it"),
        Both: new("opens and closes the day", "open and close the day"),
        Alone: string.Empty);

    /// <summary>A verb phrase as the partner's and as the owner's: "starts it" / "start it".</summary>
    private readonly record struct Phrase(string Theirs, string Yours);

    /// <summary>The words for who of the two does the first and who the last of something they could take turns at.</summary>
    /// <param name="LastAfterTheOther">The last when the other side did the first: "closes it" rather than "closes the day".</param>
    /// <param name="Alone">Before the one thing a side leads when the other side leads nothing.</param>
    private sealed record TurnWords(Phrase First, Phrase Last, Phrase LastAfterTheOther, Phrase Both, string Alone);

    private static WrappedSlideData BetweenYou(WrappedYearData data)
    {
        var contrasts = new List<WrappedText>();
        if (data.Partner is { } partner)
        {
            switch (Leader(data.Owner.Messages, partner.Messages))
            {
                case Side.Owner:
                    contrasts.Add(Owner("you") + " wrote more often");
                    break;
                case Side.Partner:
                    contrasts.Add(Partner(partner.Name) + " wrote more often");
                    break;
            }

            if (LongerSide(data.Owner.MeanMessageLength, partner.MeanMessageLength) is (var side, var ratio))
                contrasts.Add((side == Side.Owner ? Owner("you") : Partner(partner.Name)) + " wrote " + Strong($"{NumberFormat.Factor(ratio)} longer"));
        }

        WrappedText lead = "messages " + ThisYear(data);
        if (contrasts.Count > 0)
            lead += " — " + Join(", ", contrasts);

        return Slide(WrappedSlideKind.BetweenYou, data, "Between the two of you", NumberFormat.Integer(data.TotalMessages)) with
        {
            Lead = lead + ".",
            Chips = BetweenYouChips(data),
        };
    }

    private static List<WrappedText> BetweenYouChips(WrappedYearData data)
    {
        var chips = new List<WrappedText>();
        if (PlainlyComparableYear(data) is { } previous)
            chips.Add($"vs {previous.Year} " + Strong(SignedWholePercent(previous.ChangePercentage)));

        int photosAndVideos = data.PhotosCount + data.VideosCount;
        if (photosAndVideos > 0)
            chips.Add(Strong(NumberFormat.Integer(photosAndVideos)) + (photosAndVideos == 1 ? " photo or video" : " photos & videos"));

        if (data.RepliesCount > 0)
            chips.Add(Counted(data.RepliesCount, "reply", "replies"));

        return chips;
    }

    private static (Side Side, double Ratio)? LongerSide(double? ownLength, double? partnerLength)
    {
        if (ownLength is not { } mine || partnerLength is not { } theirs || mine <= 0 || theirs <= 0)
            return null;

        return mine / theirs >= LongerMessagesRatio ? (Side.Owner, mine / theirs)
            : theirs / mine >= LongerMessagesRatio ? (Side.Partner, theirs / mine)
            : null;
    }

    private static WrappedPreviousYear? ComparableYear(WrappedYearData data) =>
        data.PreviousYear is { } previous
        && previous.Messages >= StatisticsConstants.Takeaways.MinYearChangeMessages
        && data.TotalMessages >= StatisticsConstants.Takeaways.MinYearChangeMessages
            ? previous
            : null;

    // A chip and the poster have no room for words: a change that needs a note, or rounds to none, is left to its own slide.
    private static WrappedPreviousYear? PlainlyComparableYear(WrappedYearData data) =>
        ComparableYear(data) is { } previous && YearChangeNote(data, previous) is null && WholePercent(previous.ChangePercentage) != 0
            ? previous
            : null;

    private static string? YearChangeNote(WrappedYearData data, WrappedPreviousYear previous)
    {
        string? unfinished = data.CoveredTo is { } lastDay ? PeriodLabel.UnfinishedYearNote(data.Year, lastDay, data.HistoryGoesOn) : null;
        return PeriodLabel.YearChangeNote(previous.Year, previous.CoveredFrom, unfinished, HistoryBegan, " — ");
    }

    private static WrappedSlideData? Shape(WrappedYearData data)
    {
        if (BusiestMonth(data.MonthlyMessages) is not { } busiest)
            return null;

        return Slide(WrappedSlideKind.Shape, data, "The shape of your year", Peak(MonthName(data.Year, busiest)) + " was the busiest month") with
        {
            Lead = BusiestMonthLead(data, busiest),
            PeakMonth = busiest,
            Silence = data.PersonalCalendar.LongestSilence is { PeriodDuration: >= MinSilenceDays } silence ? silence : null,
        };
    }

    private static WrappedSlideData? YearVsLast(WrappedYearData data)
    {
        if (ComparableYear(data) is not { } previous)
            return null;

        WrappedText headline = data.TotalMessages == previous.Messages ? $"As many messages as in {previous.Year}"
            : WholePercent(previous.ChangePercentage) == 0 ? $"About as many messages as in {previous.Year}"
            : Peak(SignedWholePercent(previous.ChangePercentage)) + $" vs {previous.Year}";
        WrappedText lead = Strong(NumberFormat.Integer(data.TotalMessages)) + " messages against " +
                           Strong(NumberFormat.Integer(previous.Messages)) + ".";
        if (YearChangeNote(data, previous) is { } note)
            lead += " " + note;

        return Slide(WrappedSlideKind.YearVsLast, data, $"{data.Year} vs {previous.Year}", headline) with
        {
            Lead = lead,
            PeakMonth = BusiestMonth(data.MonthlyMessages),
        };
    }

    private static WrappedSlideData? FirstMessage(WrappedYearData data)
    {
        if (data.FirstMessage is not { } first || data.Milestones is not { YearNumber: > 1 })
            return null;

        var headline = PeriodLabel.DayAndMonth(first.Day) + " — " + Person(data, first.UserId, first.Name) + " wrote first";
        return Slide(WrappedSlideKind.FirstMessage, data, $"The first message of {data.Year}", headline) with { Message = first };
    }

    private static WrappedSlideData? BiggestDay(WrappedYearData data)
    {
        if (data.PersonalCalendar.BiggestDay is not { } day)
            return null;

        var streak = Streak(data.PersonalCalendar);
        return Slide(WrappedSlideKind.BiggestDay, data, "Your biggest day", PeriodLabel.DayAndMonth(day.Day)) with
        {
            Lead = BiggestDayLead(data, day),
            Streak = streak,
            Chips = streak is { } longestStreak
                ? ["longest streak · " + Strong(NumberFormat.Quantity(longestStreak.PeriodDuration, "day")) + " in a row"]
                : [],
        };
    }

    private static WrappedSlideData? LongestConversation(WrappedYearData data)
    {
        if (LongestTalk(data) is not { } longest || longest.Day == data.PersonalCalendar.BiggestDay?.Day)
            return null;

        var headline = SpelledOut(longest.Duration) + ", " + NumberFormat.Quantity(longest.Messages, "message");
        WrappedText who = longest.StarterUserId == longest.CloserUserId
            ? Subject(data, longest.StarterUserId, longest.StarterName) + " started it and had the last word."
            : Subject(data, longest.StarterUserId, longest.StarterName) + " started it, " +
              Person(data, longest.CloserUserId, longest.CloserName) + " had the last word.";
        return Slide(WrappedSlideKind.LongestConversation, data, "The longest conversation", headline) with
        {
            Lead = Strong(PeriodLabel.DayAndMonth(longest.Day)) + ". " + who,
            Session = longest,
        };
    }

    private static WrappedSlideData? PhotoDay(WrappedYearData data)
    {
        if (data.PhotoDay is not { Photos.Count: >= MinPhotoDayPhotos } photoDay)
            return null;

        string quantity = NumberFormat.Quantity(photoDay.Photos.Count, "photo");
        string sender = photoDay.Photos[0].UserId;
        var photos = photoDay.Photos.All(photo => photo.UserId == sender) ? Named(data, sender, quantity) : Peak(quantity);
        WrappedText lead = Counted(data.PhotosCount, "photo");
        if (data.VideosCount > 0)
            lead += " and " + Counted(data.VideosCount, "video");

        string first = DateFormat.Time(photoDay.Photos[0].Date), last = DateFormat.Time(photoDay.Photos[^1].Date);
        return Slide(WrappedSlideKind.PhotoDay, data, "The photo day", PeriodLabel.DayAndMonth(photoDay.Day) + " · " + photos) with
        {
            Lead = lead + $" {ThisYear(data)}.",
            Chips = [first == last ? "all at " + Strong(first) : "first at " + Strong(first) + " · last at " + Strong(last)],
        };
    }

    private static WrappedSlideData? LateNight(WrappedYearData data)
    {
        if (data.NightTalks is not { Messages: >= MinNightMessages } night)
            return null;

        var headline = Peak(NumberFormat.Integer(night.Messages)) + $" {NumberFormat.Noun(night.Messages, "message")} after midnight";
        WrappedText? whose = data.Partner is { } partner
            ? Leader(data.Owner.NightMessages, partner.NightMessages) switch
            {
                Side.Owner => "Most of them " + Owner("yours") + ". ",
                Side.Partner => "Most of them " + Partner(partner.Name) + "’s. ",
                _ => "Half of them " + Owner("yours") + ", half " + Partner(partner.Name) + "’s. ",
            }
            : null;
        WrappedText stillUp = "Still up at " + Strong(DateFormat.Time(night.Latest.Date)) +
                              $" on {PeriodLabel.DayAndMonth(night.Latest.Date)}.";
        return Slide(WrappedSlideKind.LateNight, data, "After midnight", headline) with
        {
            Lead = whose is null ? stillUp : whose + stillUp,
        };
    }

    private static WrappedSlideData? WhenYouTalk(WrappedYearData data)
    {
        if (data.TotalMessages < MinClockMessages)
            return null;

        string name = PartnerName(data);
        var peaks = (Mine: PeakHour(data.Owner), Theirs: PeakHour(data.Partner));
        WrappedText headline = peaks switch
        {
            ({ } mine, { } theirs) when mine == theirs => "You both write most at " + Peak(ClockFormat.Hour(mine)),
            ({ } mine, { } theirs) when PartOfDay(mine) == PartOfDay(theirs) => Peak(Capitalized(PartOfDay(mine))) + " for both of you",
            ({ } mine, { } theirs) => Partner(Capitalized(PartOfDay(theirs))) + $" for {name}, " + Owner(PartOfDay(mine)) + " for you",
            ({ } mine, null) => "You write most at " + Owner(ClockFormat.Hour(mine)),
            (null, { } theirs) => $"{name} writes most at " + Partner(ClockFormat.Hour(theirs)),
            _ => "Most messages come at " + Peak(ClockFormat.Hour(PeakHour(data.HourlyMessages) ?? 0)),
        };

        var sentences = new List<WrappedText>();
        if (peaks is ({ } ownHour, { } theirHour) && ownHour != theirHour)
            sentences.Add(Partner(name) + " writes most at " + Partner(ClockFormat.Hour(theirHour)) + ", " + Owner("you") + " — at " + Owner(ClockFormat.Hour(ownHour)) + ".");
        if (data.BusiestWeekday is { } weekday)
            sentences.Add("Your busiest weekday is " + Strong(WeekdayLabel.Full(weekday)) + ".");

        return Slide(WrappedSlideKind.WhenYouTalk, data, "When you talk", headline) with
        {
            Lead = sentences.Count > 0 ? Join(" ", sentences) : null,
            Chips = peaks is ({ }, { }) && data.SyncScorePercentage > 0
                ? ["active at the same hours · " + Strong(NumberFormat.Integer(WholePercent(data.SyncScorePercentage)) + "%")]
                : [],
        };
    }

    // A bot answers on demand, so who starts a conversation or a day says nothing; the chat's page hides those tabs too.
    private static WrappedSlideData? WhoLeads(WrappedYearData data)
    {
        if (data.Partner is not { } partner || data.IsBotDialog
            || data.ConversationTransitionsCount < StatisticsConstants.Takeaways.MinConversations)
            return null;

        var owner = data.Owner;
        var name = Partner(partner.Name);
        var headline = TurnsHeadline(
            Leader(owner.ConversationsStarted, partner.ConversationsStarted), Leader(owner.ConversationsEnded, partner.ConversationsEnded),
            name, ConversationTurns);
        return Slide(WrappedSlideKind.WhoLeads, data, "Who leads the conversation", headline);
    }

    private static WrappedSlideData? RepliesFaster(WrappedYearData data)
    {
        if (data.Partner is not { ConversationalReplies: >= MinConversationalRepliesEach, ConversationalReplyMedian: { } theirs } partner
            || data.Owner is not { ConversationalReplies: >= MinConversationalRepliesEach, ConversationalReplyMedian: { } mine })
            return null;

        bool toTheSecond = data.TimesToTheSecond;
        WrappedText headline = AnswerTime(mine, toTheSecond).CompareTo(AnswerTime(theirs, toTheSecond)) switch
        {
            < 0 => Owner("You") + " answer faster",
            > 0 => Partner(partner.Name) + " answers " + AboutHowFast(theirs, toTheSecond),
            _ => "You both answer " + AboutHowFast(mine, toTheSecond),
        };
        return Slide(WrappedSlideKind.RepliesFaster, data, "Who replies faster", headline) with
        {
            Lead = "Typical answer inside a conversation: " + Partner(AnswerTimeText(theirs, toTheSecond)) +
                   $" for {partner.Name}, " + Owner(AnswerTimeText(mine, toTheSecond)) + " for you.",
        };
    }

    private static WrappedSlideData? GoodMorning(WrappedYearData data)
    {
        if (data.Partner is not { } partner || data.IsBotDialog || data.PersonalCalendar.DaysWithMessages < MinDaysForDayStarters)
            return null;

        var owner = data.Owner;
        var name = Partner(partner.Name);
        Side? opener = Leader(owner.DaysOpened, partner.DaysOpened), closer = Leader(owner.DaysClosed, partner.DaysClosed);
        var headline = TurnsHeadline(opener, closer, name, DayTurns);
        var chips = new List<WrappedText>();
        if (opener is { } openingSide)
            chips.Add(AverageTime(openingSide, DayTurns.First, owner.AverageFirstMessageTime, partner.AverageFirstMessageTime));
        if (closer is { } closingSide)
            chips.Add(AverageTime(closingSide, DayTurns.Last, owner.AverageLastMessageTime, partner.AverageLastMessageTime));

        return Slide(WrappedSlideKind.GoodMorning, data, "Good morning, good night", headline) with { Chips = chips };

        // The averages run over the days the side opened or closed, not over every day it wrote on.
        WrappedText AverageTime(Side side, Phrase does, TimeSpan mine, TimeSpan theirs) => side == Side.Owner
            ? Owner("you") + $" {does.Yours} · on average at " + Strong(DateFormat.Time(mine))
            : name + $" {does.Theirs} · on average at " + Strong(DateFormat.Time(theirs));
    }

    private static WrappedText TurnsHeadline(Side? first, Side? last, WrappedText partner, TurnWords words) => (first, last) switch
    {
        (Side.Partner, Side.Owner) => partner + $" {words.First.Theirs}, " + Owner("you") + $" {words.LastAfterTheOther.Yours}",
        (Side.Owner, Side.Partner) => Owner("You") + $" {words.First.Yours}, " + partner + $" {words.LastAfterTheOther.Theirs}",
        (Side.Partner, Side.Partner) => partner + $" {words.Both.Theirs}",
        (Side.Owner, Side.Owner) => Owner("You") + $" {words.Both.Yours}",
        (Side.Partner, null) => partner + $" {words.Alone}{words.First.Theirs}",
        (Side.Owner, null) => Owner("You") + $" {words.Alone}{words.First.Yours}",
        (null, Side.Partner) => partner + $" {words.Alone}{words.Last.Theirs}",
        (null, Side.Owner) => Owner("You") + $" {words.Alone}{words.Last.Yours}",
        _ => "You take turns",
    };

    // Read in an export, "this year" would be the reader's, not the deck's.
    private static string ThisYear(WrappedYearData data) =>
        data.IsCurrentYear ? "so far this year"
        : data.HistoryGoesOn ? "this year"
        : $"in {data.Year.ToString(CultureInfo.InvariantCulture)}";

    private static WrappedSlideData? Reactions(WrappedYearData data)
    {
        if (data.Partner is not { } partner
            || data.Owner.ReactionsGiven + partner.ReactionsGiven < MinReactionsGiven
            || data.TopReaction is null)
            return null;

        var headline = Owner("You") + $" reacted {NumberFormat.Quantity(data.Owner.ReactionsGiven, "time")}, " +
                       Partner(partner.Name) + $" — {NumberFormat.Integer(partner.ReactionsGiven)}";
        var chips = new List<WrappedText>();
        if (data.Owner.FavoriteReaction is { Count: >= MinFavoriteReactionUses } mine)
            chips.Add(Owner("your") + " favorite · " + Strong($"{mine.Emoji} {NumberFormat.Integer(mine.Count)}"));
        if (partner.FavoriteReaction is { Count: >= MinFavoriteReactionUses } theirs)
            chips.Add(Partner(partner.Name) + "’s favorite · " + Strong($"{theirs.Emoji} {NumberFormat.Integer(theirs.Count)}"));

        return Slide(WrappedSlideKind.Reactions, data, "Reactions", headline) with { Chips = chips };
    }

    private static WrappedSlideData? Words(WrappedYearData data)
    {
        if (data.Partner is not { } partner || !HasOwnWords(data.Owner) || !HasOwnWords(partner))
            return null;

        string mine = data.Owner.TopWords[0].Word;
        string theirs = partner.TopWords[0].Word;
        WrappedText headline = mine == theirs
            ? "You both said " + Quoted(Peak(mine)) + " the most"
            : "Your word was " + Quoted(Owner(mine)) + $", {partner.Name}’s — " + Quoted(Partner(theirs));
        return Slide(WrappedSlideKind.Words, data, $"Words of {data.Year}", headline);
    }

    private static WrappedSlideData? WordsOfTheYears(WrappedYearData data)
    {
        if (data.TotalMessages < MinWordYearMessages
            || data.WordsOfTheYears.Count < MinWordYears
            || data.WordsOfTheYears.FirstOrDefault(yearWord => yearWord.Year == data.Year) is not { } word)
            return null;

        var first = data.WordsOfTheYears[0];
        return Slide(WrappedSlideKind.WordsOfTheYears, data, "Word of the year", $"{data.Year} was the year of " + Quoted(Peak(word.Word))) with
        {
            Lead = first.Word == word.Word
                ? $"The same word as in {first.Year}."
                : "From " + Quoted(Strong(first.Word)) + $" in {first.Year} to " + Quoted(Peak(word.Word)) + $" in {data.Year}.",
        };
    }

    private static WrappedSlideData? LongestMessage(WrappedYearData data)
    {
        if (data.LongestMessage is not { Count: >= MinLongestMessageChars } longest)
            return null;

        var headline = NumberFormat.Quantity(longest.Count, "character") + " from " + Person(data, longest.UserId, longest.Name);
        WrappedText lead = PeriodLabel.DayAndMonth(longest.Day);
        if (data.People.FirstOrDefault(person => person.UserId == longest.UserId) is { MeanMessageLength: { } authorLength } author
            && authorLength > 0
            && longest.Count / authorLength is >= MinUsualMessagesInTheLongest and var usual)
        {
            string whose = author.IsOwner ? "your" : $"{author.Name}’s";
            lead += " — as long as " + Strong(NumberFormat.Integer(usual)) + $" of {whose} usual messages";
        }

        return Slide(WrappedSlideKind.LongestMessage, data, "The longest message", headline) with
        {
            Lead = lead + ".",
            Message = longest,
        };
    }

    private static WrappedSlideData? CornerOfTheInternet(WrappedYearData data)
    {
        if (data.TopSites is not [{ Links: >= MinTopSiteLinks } top, ..])
            return null;

        var headline = Peak(top.Host) + $" — {NumberFormat.Quantity(top.Links, "link")}";
        return Slide(WrappedSlideKind.CornerOfTheInternet, data, "Your corner of the internet", headline) with
        {
            Lead = Counted(data.LinksCount, "link") + " to " + Counted(data.LinkedSitesCount, "site") +
                   $" {ThisYear(data)}.",
        };
    }

    private static WrappedSlideData? Calls(WrappedYearData data)
    {
        if (data.TotalCallTime < MinCallsSlideTime)
            return null;

        var tiles = new List<WrappedTile>();
        if (data.LongestCallSeconds > 0)
            tiles.Add(new WrappedTile("Longest call", Compact(TimeSpan.FromSeconds(data.LongestCallSeconds)), "in one go"));
        if (data.TimedCallsCount > 1)
            tiles.Add(new WrappedTile("Average call", Compact(data.AverageCallTime), $"of {NumberFormat.Quantity(data.TimedCallsCount, "call")} with a known length"));

        return Slide(WrappedSlideKind.Calls, data, "Time on calls", Peak(SpelledOut(data.TotalCallTime))) with
        {
            Lead = $"across {NumberFormat.Quantity(data.TotalCallsCount, "call")}",
            Tiles = tiles,
        };
    }

    private static WrappedSlideData? LittleThings(WrappedYearData data)
    {
        var tiles = new List<WrappedTile>();
        if (Reactions(data) is null && data.TopReaction is { Count: >= MinFavoriteReactionUses } reaction)
            tiles.Add(new WrappedTile("Favorite reaction", reaction.Emoji, NumberFormat.Quantity(reaction.Count, "time")));

        int recordings = data.VoiceMessagesCount + data.VideoMessagesCount;
        if (recordings >= MinRecordings && data.VoiceAndVideoDuration >= MinRecordingsTime)
            tiles.Add(new WrappedTile("Voice & video", Compact(data.VoiceAndVideoDuration), NumberFormat.Quantity(recordings, "recording")));

        if (data.TotalCallTime >= MinCallTime && data.TotalCallTime < MinCallsSlideTime)
            tiles.Add(new WrappedTile("Calls", Compact(data.TotalCallTime), NumberFormat.Quantity(data.TotalCallsCount, "call")));

        if (tiles.Count == 0)
            return null;

        return Slide(WrappedSlideKind.LittleThings, data, "The little things", "Small numbers, still yours") with
        {
            Tiles = tiles.Take(MaxLittleThings).ToList(),
        };
    }

    // A chat is a year old by the year's last day with messages, not merely for having begun in an earlier year.
    private static WrappedSlideData? Milestones(WrappedYearData data)
    {
        if (data.Milestones is not { } milestones
            || data.PersonalCalendar.Days is not [.., var lastDay]
            || milestones.FirstDay.AddYears(1) > lastDay.Day)
            return null;

        WrappedText lead = $"Since {PeriodLabel.DayAndMonth(milestones.FirstDay)} {milestones.FirstDay.Year.ToString(CultureInfo.InvariantCulture)}.";
        if (milestones is { Milestone: { } milestone, MilestoneDay: { } milestoneDay })
            lead += $" On {PeriodLabel.DayAndMonth(milestoneDay)} you passed message " + Peak($"№ {NumberFormat.Integer(milestone)}") + ".";

        var headline = "Your " + Peak($"{NumberFormat.Ordinal(milestones.YearNumber)} year") + " together";
        return Slide(WrappedSlideKind.Milestones, data, "Milestones", headline) with { Lead = lead };
    }
}

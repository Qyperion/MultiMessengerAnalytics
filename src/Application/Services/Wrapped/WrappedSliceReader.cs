using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Wrapped;
using MultiMessengerAnalytics.Domain.Models;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Wrapped;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

/// <summary>Maps the slice's analysis: counts come from the modules behind the tabs, what no tab shows from
/// <see cref="WrappedFacts"/>.</summary>
internal sealed class WrappedSliceReader
{
    private const int TopCount = 5;
    private const int MonthsInYear = 12;
    private const int HoursInDay = 24;

    private readonly DialogAnalysisResult _slice;
    private readonly string _ownerId;
    private readonly string? _partnerId;
    private readonly int _year;
    private readonly bool _showCommonWords;
    private readonly DayBoundary _dayBoundary;
    private readonly UserMessagesStatistics _everyone;
    private readonly Dictionary<string, UserMessagesStatistics> _statisticsById;
    private readonly Dictionary<string, User> _userById;
    private readonly WrappedFacts _facts;

    public WrappedSliceReader(
        DialogAnalysisResult slice, IReadOnlyCollection<User> historyUsers, string ownerId, int year, bool showCommonWords)
    {
        _slice = slice;
        _ownerId = ownerId;
        _year = year;
        _showCommonWords = showCommonWords;
        _dayBoundary = slice.Configuration.DayBoundary;
        _everyone = slice.WholeDialogStatistics;
        _statisticsById = slice.ParticipantsStatistics
            .ToDictionary(statistics => statistics.MemberId, StringComparer.Ordinal);

        // The slice's own names win: its tabs show them, told apart where two people share a name.
        _userById = slice.Users.Concat(historyUsers)
            .GroupBy(user => user.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        _facts = new WrappedFacts(slice);

        _partnerId = slice.DialogKind == DialogKind.Group
            ? null
            : historyUsers.Select(user => user.Id).FirstOrDefault(id => !string.IsNullOrEmpty(id) && id != ownerId);
    }

    private bool IsGroup => _slice.DialogKind == DialogKind.Group;

    private int TotalMessages => _everyone.CountStatistics.MessagesCount;

    public static WrappedPerson SilentPerson(string userId, IReadOnlyCollection<User> users, bool isOwner) => new()
    {
        UserId = userId,
        Name = users.FirstOrDefault(user => user.Id == userId) is { } user ? MemberDisplayName.Of(user) : MemberDisplayName.Of(userId, userId),
        IsOwner = isOwner,
        MonthlyMessages = new int[MonthsInYear],
        HourlyMessages = new int[HoursInDay],
    };

    public WrappedYearData Read(string recipientName)
    {
        var people = ReadPeople();
        var owner = people.First(person => person.UserId == _ownerId);
        var calendar = ReadCalendar(
            _everyone.DateStatistics, _facts.Days, _slice.Highlights.BiggestDay is { } biggestDay ? ToDay(biggestDay) : null);
        var media = _everyone.MediaStatistics;
        var recordings = _everyone.VoiceMessageAnalysis;
        var calls = _everyone.CallStatistics;

        return new WrappedYearData
        {
            Year = _year,
            Kind = _slice.DialogKind,
            RecipientName = recipientName,
            HasData = true,
            TimesToTheSecond = _slice.Tells(SourceData.Seconds),
            DayStart = TimeSpan.FromHours(_dayBoundary.StartHour),
            Owner = owner,
            Partner = _partnerId is null ? null : people.First(person => person.UserId == _partnerId),
            People = people,

            TotalMessages = TotalMessages,
            MonthlyMessages = _facts.MonthlyMessages(_year),
            HourlyMessages = HourClock.MessagesOf(_everyone.DateStatistics),
            BusiestWeekday = _slice.Highlights.BusiestWeekday?.Day,
            SyncScorePercentage = _slice.ActivitySynchrony.OverallSyncScore * 100,

            TopWords = TopWordsOf(_everyone.WordsStatistics),
            WordOfTheYear = WordOfTheYear(),
            TopEmoji = _slice.Highlights.TopEmoji is { Count: >= StatisticsDisplayConstants.Highlights.MinUsesForTopEmoji } emoji
                ? new EmojiElement(emoji.Emoji, emoji.Count)
                : null,

            PhotosCount = media.CountOf(MediaType.Photo),
            VideosCount = media.CountOf(MediaType.Video),
            VoiceMessagesCount = media.CountOf(MediaType.VoiceMsg),
            VideoMessagesCount = media.CountOf(MediaType.VideoMsg),
            VoiceAndVideoDuration = recordings.TotalDuration,
            TotalCallTime = TimeSpan.FromSeconds(calls.TotalDurationSeconds),
            LongestCallSeconds = calls.LongestCallDurationSeconds ?? 0,
            TotalCallsCount = calls.TotalCallsCount,
            AverageCallTime = TimeSpan.FromSeconds(calls.AverageCallDurationSeconds ?? 0),
            TimedCallsCount = calls.TimedCallsCount,
            TopSites = media.Links.Take(TopCount).Select(site => new WrappedSite(site.Host, site.LinksCount)).ToList(),
            LinksCount = media.LinksCount,
            LinkedSitesCount = media.Links.Count,
            PhotoDay = ReadPhotoDay(),

            RepliesCount = _everyone.ReplyStatistics?.TotalReplies ?? 0,
            TopReactions = _everyone.ReactionStatistics?.TopReactions.Take(TopCount).Select(ToSummary).ToList() ?? [],

            SessionsCount = _slice.SessionStatistics.SessionsCount,
            ConversationTransitionsCount = _slice.ConversationFlow.AnalyzedTransitionsCount,
            LongestSession = ReadLongestSession(),

            Calendar = calendar,
            OwnerCalendar = ReadOwnerCalendar(),

            FirstMessage = ReadFirstMessage(),
            LongestMessage = ReadLongestMessage(),
            NightTalks = ReadNightTalks(),

            InGroup = IsGroup ? ReadGroup(owner, people) : null,
            StyleComparison = IsGroup ? ReadStyleComparison() : null,
        };
    }

    private WrappedSession? ReadLongestSession() =>
        _slice.Highlights.LongestSession is { } longest
            ? ToSession(_slice.SessionStatistics.Sessions
                .FirstOrDefault(session => session.Start == longest.Start && session.Messages.Count == longest.MessagesCount))
            : null;

    private WrappedCalendar? ReadOwnerCalendar() =>
        IsGroup && _statisticsById.TryGetValue(_ownerId, out var ownerStatistics)
            ? ReadCalendar(ownerStatistics.DateStatistics, _facts.DaysOf(_ownerId), biggestDay: null)
            : null;

    private WrappedMessage? ReadLongestMessage() =>
        _slice.Highlights.LongestMessage is { } longest
            ? MessageOf(longest.MessageId, longest.UserId, longest.Date, longest.TextPreview, longest.Chars)
            : null;

    private List<WrappedPerson> ReadPeople()
    {
        var people = _statisticsById.Values.Select(ReadPerson).ToList();
        foreach (var (userId, isOwner) in new[] { (_ownerId, true), (_partnerId, false) })
        {
            if (userId is not null && people.All(person => person.UserId != userId))
                people.Add(ReadSilentPerson(userId, isOwner));
        }

        return people.OrderByDescending(person => person.Messages).ToList();
    }

    private WrappedPerson ReadPerson(UserMessagesStatistics statistics)
    {
        string userId = statistics.MemberId;
        var counts = statistics.CountStatistics;
        var counterpart = PrivateCounterpart(userId);
        var conversationRole = _slice.ConversationFlow.ResultByUserId.GetValueOrDefault(userId);
        var opener = _slice.DailyOpenerStatistics.UsersResults.FirstOrDefault(result => result.UserId == userId);
        var latency = _slice.ResponseLatency.ResultByUserId.GetValueOrDefault(userId);

        return new WrappedPerson
        {
            UserId = userId,
            Name = NameOf(userId),
            IsOwner = userId == _ownerId,
            Messages = counts.MessagesCount,
            Share = _slice.MessageShareOf(statistics),
            Words = counts.WordsCount,
            MeanMessageLength = counts.TextMessagesCount >= MinTextMessagesForLength ? counts.MeanMessageLength : null,
            MonthlyMessages = _facts.MonthlyMessagesOf(userId, _year),
            HourlyMessages = HourClock.MessagesOf(statistics.DateStatistics),
            TopWords = TopWordsOf(statistics.WordsStatistics),
            ExclusiveWords = counterpart is null
                ? []
                : ExclusiveWords.Of(statistics, [counterpart], _showCommonWords, _slice.CommonWords).Take(TopCount).ToList(),
            ConversationsStarted = conversationRole?.ReviverCount ?? 0,
            ConversationsEnded = conversationRole?.KillerCount ?? 0,
            DaysOpened = opener?.DaysOpened ?? 0,
            DaysClosed = opener?.DaysClosed ?? 0,
            AverageFirstMessageTime = opener?.AverageFirstMessageTime ?? TimeSpan.Zero,
            AverageLastMessageTime = opener?.AverageLastMessageTime ?? TimeSpan.Zero,
            ConversationalReplies = latency?.TurnsCount ?? 0,
            ConversationalReplyMedian = latency?.MedianResponse,
            NightMessages = _facts.NightMessagesOf(userId),
            ReactionsGiven = ReactionsOn(counterpart),
            FavoriteReaction = FavoriteReactionOf(counterpart),
        };
    }

    private WrappedPerson ReadSilentPerson(string userId, bool isOwner)
    {
        var counterpart = PrivateCounterpart(userId);
        return SilentPerson(userId, _userById.Values, isOwner) with
        {
            ReactionsGiven = ReactionsOn(counterpart),
            FavoriteReaction = FavoriteReactionOf(counterpart),
        };
    }

    // In a private chat the reactions on one side's messages are the other side's, except the author's own taps.
    private UserMessagesStatistics? PrivateCounterpart(string userId)
    {
        if (_partnerId is null)
            return null;

        string? counterpartId = userId == _ownerId ? _partnerId : userId == _partnerId ? _ownerId : null;
        return counterpartId is null ? null : _statisticsById.GetValueOrDefault(counterpartId);
    }

    private int ReactionsOn(UserMessagesStatistics? counterpart) =>
        counterpart is null ? 0 : _facts.ReactionsByOthersOn(counterpart.MemberId).Sum(reaction => reaction.Count);

    private ReactionSummary? FavoriteReactionOf(UserMessagesStatistics? counterpart) =>
        counterpart is not null && _facts.ReactionsByOthersOn(counterpart.MemberId).RankByEmoji().FirstOrDefault() is { } favorite
            ? ToSummary(favorite)
            : null;

    private WordElement? WordOfTheYear() =>
        _slice.Highlights.TopWords.WhereShown(_showCommonWords, _slice.CommonWords).FirstOrDefault() is
        { Count: >= StatisticsDisplayConstants.Highlights.MinUsesForTopWord } word
            ? word
            : null;

    private List<WordElement> TopWordsOf(WordsStatistics words) => words.WordsCounts
        .WhereShown(_showCommonWords, _slice.CommonWords)
        .Where(word => word.Word.Length >= StatisticsConstants.Words.DefaultMinWordLength)
        .Take(TopCount)
        .ToList();

    private static WrappedCalendar ReadCalendar(DateStatistics dates, IReadOnlyList<CalendarDay> calendarDays, WrappedDay? biggestDay)
    {
        if (calendarDays.Count == 0)
            return WrappedCalendar.Empty;

        var days = calendarDays.Select(day => new WrappedDay(day.Day, day.MessagesCount, day.FirstMessageId)).ToList();

        return new WrappedCalendar
        {
            Days = days,
            BiggestDay = biggestDay ?? days.MaxBy(day => day.Messages),
            LongestStreak = dates.MaxPeriodWithMessages,
            LongestSilence = dates.MaxPeriodWithoutMessages,
        };
    }

    private static WrappedDay ToDay(DayHighlight day) => new(day.Date, day.MessagesCount, day.FirstMessageId);

    private WrappedSession? ToSession(DialogSession? session) => session is null
        ? null
        : new WrappedSession
        {
            Day = _dayBoundary.DayOf(session.Start),
            Start = session.Start,
            End = session.End,
            Messages = session.Messages.Count,
            AuthorsCount = session.Messages.DistinctBy(message => message.FromId, StringComparer.Ordinal).Count(),
            FirstMessageId = session.Messages[0].MessageId,
            StarterUserId = session.StarterUserId,
            StarterName = NameOf(session.StarterUserId),
            CloserUserId = session.CloserUserId,
            CloserName = NameOf(session.CloserUserId),
        };

    private WrappedMessage? ReadFirstMessage() => _slice.Highlights.FirstMessage is { UserId.Length: > 0 } first
        ? MessageOf(first.MessageId, first.UserId, first.Date, first.TextPreview)
        : null;

    private WrappedNightTalks? ReadNightTalks() => _facts.LateNights is { } nights
        ? new WrappedNightTalks
        {
            Messages = nights.MessagesCount,
            End = _facts.NightEnd,
            Latest = MessageOf(nights.Latest.MessageId, nights.Latest.FromId, nights.Latest.Date, TextPreview.Of(nights.Latest.Text)),
            BusiestNights = nights.BusiestNights
                .Select(night => new WrappedLateNight(
                    night.Day,
                    night.Messages.Select(message => new WrappedNightMessage(message.Date.TimeOfDay, message.FromId)).ToList()))
                .ToList(),
        }
        : null;

    private WrappedPhotoDay? ReadPhotoDay() => _facts.PhotoDay is { } photoDay
        ? new WrappedPhotoDay
        {
            Day = photoDay.Day,
            Photos = photoDay.Photos.Select(message => new WrappedPhoto(message.Date, message.FromId)).ToList(),
            FirstMessageId = photoDay.Photos[0].MessageId,
        }
        : null;

    private WrappedGroupYear ReadGroup(WrappedPerson owner, IReadOnlyList<WrappedPerson> people)
    {
        var network = _slice.InteractionNetwork;
        List<WrappedMemberCount> Ranked(IEnumerable<InteractionEdge> edges, Func<InteractionEdge, string> memberOf) => edges
            .Select(edge => new WrappedMemberCount(memberOf(edge), NameOf(memberOf(edge)), edge.Count))
            .ToList();

        var authors = people.Where(person => person.Messages > 0).ToList();
        var mostReplied = _slice.GroupRecords.MostRepliedToMessage;
        var mostReacted = _slice.Highlights.MostReactedMessage;

        return new WrappedGroupYear
        {
            OwnerRank = 1 + people.TakeWhile(person => !person.IsOwner).Count(),
            OwnerIsTied = authors.Any(author => !author.IsOwner && author.Messages == owner.Messages),
            AuthorsCount = authors.Count,
            RepliesReceived = network.RepliesReceivedByUserId.GetValueOrDefault(_ownerId),
            RepliesSent = network.RepliesSentByUserId.GetValueOrDefault(_ownerId),
            Repliers = Ranked(network.ReplyEdges.Where(edge => edge.ToUserId == _ownerId), edge => edge.FromUserId),
            RepliedTo = Ranked(network.ReplyEdges.Where(edge => edge.FromUserId == _ownerId), edge => edge.ToUserId),
            SessionsWithOwner = _facts.SessionsWith(_ownerId),
            MostRepliedMessage = mostReplied is null
                ? null
                : MessageOf(mostReplied.MessageId, mostReplied.UserId, mostReplied.Date, mostReplied.TextPreview, mostReplied.ReplyCount),
            MostReactedMessage = mostReacted is null
                ? null
                : MessageOf(mostReacted.MessageId, mostReacted.UserId, mostReacted.Date, mostReacted.TextPreview, mostReacted.ReactionsCount),
        };
    }

    private StyleComparisonData? ReadStyleComparison()
    {
        if (_statisticsById.GetValueOrDefault(_ownerId)?.CountStatistics is not
            { TextMessagesCount: >= MinTextMessagesForLength, MeanMessageLength: { } ownMeanLength } own)
            return null;

        var everyone = _everyone.CountStatistics;
        int restTextMessages = everyone.TextMessagesCount - own.TextMessagesCount;
        return restTextMessages >= MinTextMessagesForLength
            ? new StyleComparisonData(ownMeanLength, (double)(everyone.CharsCount - own.CharsCount) / restTextMessages)
            : null;
    }

    private static ReactionSummary ToSummary(ReactionCount reaction) => new(
        ReactionLabel.Glyph(reaction.Emoji, reaction.IsCustomEmoji),
        reaction.Count);

    private WrappedMessage MessageOf(string messageId, string userId, DateTime date, string preview, int count = 0) => new()
    {
        MessageId = messageId,
        UserId = userId,
        Name = NameOf(userId),
        Day = _dayBoundary.DayOf(date),
        Date = date,
        Preview = preview,
        Count = count,
    };

    private string NameOf(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return string.Empty;

        return _userById.TryGetValue(userId, out var user) ? MemberDisplayName.Of(user) : MemberDisplayName.Of(userId, userId);
    }
}

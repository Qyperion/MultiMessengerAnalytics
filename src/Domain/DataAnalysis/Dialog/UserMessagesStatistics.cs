using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

public record UserMessagesStatistics
{
    /// <summary><see langword="null"/> for the whole-dialog aggregate.</summary>
    public User? User { get; }
    public CountStatistics CountStatistics { get; }
    private readonly List<CountStatistics> _topCountStatistics = [];

    public IReadOnlyList<CountStatistics> TopCountStatistics => _topCountStatistics;
    public MediaStatistics MediaStatistics { get; }
    public WordsStatistics WordsStatistics { get; }
    public DateStatistics DateStatistics { get; }
    public WritingAnalysis WritingAnalysis { get; }
    public CallStatistics CallStatistics { get; }

    /// <summary>Null when the source does not tell which message a reply answers.</summary>
    public ReplyStatistics? ReplyStatistics { get; }

    /// <summary>Null when the source does not tell which messages were edited.</summary>
    public EditStatistics? EditStatistics { get; }

    public VoiceMessageAnalysis VoiceMessageAnalysis { get; }

    /// <summary>Null when the source has no reactions.</summary>
    public ReactionStatistics? ReactionStatistics { get; }

    public QuestionStatistics QuestionStatistics { get; }
    public WordsByYearStatistics WordsByYear { get; }
    public EmojiVariety EmojiVariety { get; }
    public TextSmileyStatistics TextSmileys { get; }
    public FormattingStatistics Formatting { get; }
    public BotUsageStatistics BotUsage { get; }
    public StickerStatistics Stickers { get; }
    public RhythmStatistics Rhythm { get; }
    public StylometricFingerprint StylometricFingerprint { get; }

    private readonly StatisticsConfiguration _configuration;

    private UserMessagesStatistics(
        User? user, MessagesCache cache, StatisticsConfiguration configuration, ReplyStatistics? replyStatistics,
        TimePeriod? window, IReadOnlyList<GroupCallRecord> groupCalls)
    {
        User = user;
        _configuration = configuration;

        CountStatistics = new CountStatistics(cache, _configuration);
        MediaStatistics = new MediaStatistics(cache);
        WordsStatistics = new WordsStatistics(cache);
        DateStatistics = new DateStatistics(cache, _configuration.DayBoundary, window);
        WritingAnalysis = new WritingAnalysis(cache);
        CallStatistics = new CallStatistics(cache, byMonth: user is null, groupCalls);
        ReplyStatistics = replyStatistics;
        EditStatistics = configuration.Tells(SourceData.Edits)
            ? new EditStatistics(cache, knowsEditTimes: configuration.Tells(SourceData.EditDates))
            : null;
        VoiceMessageAnalysis = new VoiceMessageAnalysis(cache);
        ReactionStatistics = configuration.Tells(SourceData.Reactions) ? new ReactionStatistics(cache) : null;
        QuestionStatistics = new QuestionStatistics(cache);
        WordsByYear = new WordsByYearStatistics(cache);
        EmojiVariety = EmojiVariety.Of(cache);
        TextSmileys = new TextSmileyStatistics(cache);
        Formatting = new FormattingStatistics(cache);
        BotUsage = new BotUsageStatistics(cache.AllMessages);
        Stickers = new StickerStatistics(cache.AllMessages);
        Rhythm = new RhythmStatistics(cache.AllMessages, configuration.DayBoundary);

        StylometricFingerprint = new StylometricFingerprint(
            CountStatistics, WritingAnalysis.MessagesPattern, WordsStatistics);

        CalculateTopStatistics(cache);
    }

    /// <summary>A participant's reply speed comes from the dialog-wide pairs: the messages they answer lie outside
    /// their scope. Only the aggregate spans the context's window.</summary>
    internal static UserMessagesStatistics FromScope(UserScope scope, DialogAnalysisContext context)
    {
        var cache = new MessagesCache(scope);
        var replyStatistics = !context.Configuration.Tells(SourceData.ReplyLinks) ? null
            : scope.User is { } participant
                ? ReplyStatistics.ForParticipant(cache.AllMessages, [.. context.ReplyResponseTimesByAuthor[participant.Id]])
                : new ReplyStatistics(context.Replies, cache.AllMessages);
        var window = scope.User is null ? context.Window : null;
        IReadOnlyList<GroupCallRecord> groupCalls = scope.User is { } member
            ? [.. context.GroupCalls.Where(call => string.Equals(call.StarterId, member.Id, StringComparison.Ordinal))]
            : context.GroupCalls;

        return new(scope.User, cache, context.Configuration, replyStatistics, window, groupCalls);
    }

    private void CalculateTopStatistics(MessagesCache cache)
    {
        var orderedFacts = cache.TextFacts
            .OrderByDescending(fact => fact.TextLength)
            .ToList();

        foreach (var count in StatisticsConstants.TopMessages.TopCounts)
        {
            if (count > orderedFacts.Count)
                break;

            var topFacts = orderedFacts.Take(count).ToList();
            _topCountStatistics.Add(new CountStatistics(MessagesCache.FromTextFacts(topFacts), _configuration, inWritingOrder: false));
        }
    }
}

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

public sealed record DialogAnalysisResult
{
    public Guid Id { get; } = Guid.NewGuid();
    public string TargetDialogId { get; }
    public string TargetDialogName { get; }
    public string LastMessageId { get; }

    public DialogKind DialogKind { get; }

    public StatisticsConfiguration Configuration { get; }

    /// <inheritdoc cref="StatisticsConfiguration.Tells"/>
    public bool Tells(SourceData data) => Configuration.Tells(data);

    /// <summary>The day of the first authored message, so a service line before it opens no period. For a slice of a longer
    /// history, the slice's first day when the history already ran then.</summary>
    public DateTime FirstCoveredDay { get; }

    /// <summary>Includes synthetic "Deleted Account" entries for FromIds absent from the input users.</summary>
    public IReadOnlyList<User> Users { get; }
    public IReadOnlyCollection<Message> Messages { get; }

    /// <summary>Empty for private dialogs and for loads without participant data.</summary>
    public IReadOnlyList<ChatMember> Roster { get; }

    /// <summary>The whole-dialog aggregate first, then one entry per participant.</summary>
    public IReadOnlyList<UserMessagesStatistics> UsersStatistics { get; }

    /// <summary><see cref="UsersStatistics"/> without the whole-dialog aggregate.</summary>
    public IReadOnlyList<UserMessagesStatistics> ParticipantsStatistics { get; }

    public UserMessagesStatistics WholeDialogStatistics { get; }

    /// <summary>The whole dialog's messages, its service messages left out (<see cref="Message.IsAuthored"/>), so the
    /// participants' message shares add up to 100 %.</summary>
    public int AuthoredMessagesCount => WholeDialogStatistics.CountStatistics.MessagesCount;

    /// <summary>The messages <see cref="AuthoredMessagesCount"/> counts.</summary>
    public IEnumerable<Message> AuthoredMessages => Messages.Where(message => message.IsAuthored);

    /// <summary>A 0..1 fraction; zero while nobody has written.</summary>
    public double MessageShareOf(UserMessagesStatistics participant) => AuthoredMessagesCount > 0
        ? (double)participant.CountStatistics.MessagesCount / AuthoredMessagesCount
        : 0;

    public CommonWords CommonWords { get; }

    // null! defaults: the parallel waves in the constructor assign these where the compiler cannot see it.
    public ChartStatistics BaseChartStatistics { get; private set; } = null!;
    public RapidFireMessagingAnalysis RapidFireMessaging { get; private set; } = null!;
    public DialogSessionStatistics SessionStatistics { get; private set; } = null!;
    public SessionCoAttendanceStatistics SessionCoAttendance { get; private set; } = null!;
    public TrendStatistics TrendStatistics { get; private set; } = null!;
    public EraStatistics Eras { get; private set; } = null!;
    public ActiveAuthorsTimeline ActiveAuthors { get; private set; } = null!;
    public InitiativeStatistics InitiativeStatistics { get; private set; } = null!;
    public ConversationFlowStatistics ConversationFlow { get; private set; } = null!;
    public ResponseLatencyStatistics ResponseLatency { get; private set; } = null!;
    public DailyOpenerStatistics DailyOpenerStatistics { get; private set; } = null!;
    public MonologueStatistics MonologueStatistics { get; private set; } = null!;
    public FollowUpStatistics FollowUps { get; private set; } = null!;
    public ActivitySynchronyStatistics ActivitySynchrony { get; private set; } = null!;
    public YearOverYearStatistics YearOverYear { get; private set; } = null!;
    public DialogQuestionStatistics Questions { get; private set; } = null!;
    public ReciprocityStatistics Reciprocity { get; private set; } = null!;
    public SignatureWordsStatistics SignatureWords { get; private set; } = null!;

    /// <summary>Null when the source does not tell which messages were forwarded.</summary>
    public ForwardStatistics? Forwards { get; private set; }

    /// <summary>Null when the source has no reactions.</summary>
    public GivenReactionStatistics? GivenReactions { get; private set; }

    /// <summary>Null when the source has no reactions.</summary>
    public MostReactedMediaStatistics? MostReactedMedia { get; private set; }

    public HighlightsStatistics Highlights { get; private set; } = null!;
    public PinStatistics Pins { get; private set; } = null!;
    public GroupCallInviteStatistics GroupCallInvites { get; private set; } = null!;
    public PollStatistics Polls { get; private set; } = null!;
    public ServiceEventStatistics ServiceEvents { get; private set; } = null!;
    public GroupRecordsStatistics GroupRecords { get; private set; } = null!;
    public InteractionNetworkStatistics InteractionNetwork { get; private set; } = null!;
    public NetworkStructureStatistics NetworkStructure { get; private set; } = null!;
    public InfluenceStatistics Influence { get; private set; } = null!;
    public InfluenceTimeline InfluenceTimeline { get; private set; } = null!;

    /// <summary>Null when the source does not tell who joined and who left.</summary>
    public MembershipStatistics? Membership { get; private set; }

    public InviteGraphStatistics InviteGraph { get; private set; } = null!;
    public MemberDynamicsStatistics MemberDynamics { get; private set; } = null!;
    public ParticipationConcentrationStatistics ParticipationConcentration { get; private set; } = null!;
    public MemberRolesStatistics MemberRoles { get; private set; } = null!;

    /// <summary>The analysis throws on no messages and dates nothing from lines no one wrote, so messages without one of
    /// a person's (an empty group, a chat of pins alone, a period of service messages) are not analyzed.</summary>
    public static bool HasAnalyzableMessages(IEnumerable<Message> messages) => messages.Any(message => message.IsAuthored);

    /// <param name="participantOrder">A private chat's owner first, or a slice's parent-history order; without it
    /// participants follow their first message.</param>
    /// <param name="window">A slice's covered days, which whole-dialog day counts span instead of its messages.</param>
    /// <param name="pollParticipants">A slice's source's <see cref="PollStatistics.Participants"/>: people of the whole
    /// chat vote in a poll, not only those who wrote in the slice. The analysis's own participants when not given.</param>
    public DialogAnalysisResult(string targetDialogId, string targetDialogName,
        IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration, DialogKind dialogKind,
        IReadOnlyCollection<ChatMember>? roster = null,
        IReadOnlyList<string>? participantOrder = null,
        TimePeriod? window = null,
        int? pollParticipants = null,
        CancellationToken cancellationToken = default)
        : this(targetDialogId, targetDialogName, messages,
            DialogAnalysisContext.Build(
                messages, users, configuration, participantOrder, window, AnalysisParallelism.For(cancellationToken)),
            dialogKind, roster, pollParticipants, cancellationToken)
    {
    }

    /// <param name="context">Built from <paramref name="messages"/>. Not retained, so per-message facts don't pin memory
    /// past this constructor.</param>
    internal DialogAnalysisResult(string targetDialogId, string targetDialogName,
        IReadOnlyCollection<Message> messages, DialogAnalysisContext context, DialogKind dialogKind,
        IReadOnlyCollection<ChatMember>? roster, int? pollParticipants, CancellationToken cancellationToken)
    {
        LastMessageId = AnalysisInput.LastMessageIdOf(messages);
        TargetDialogId = targetDialogId;
        TargetDialogName = targetDialogName;
        DialogKind = dialogKind;
        Configuration = context.Configuration;

        Messages = messages;
        Roster = roster?
            .Where(member => !string.IsNullOrEmpty(member?.UserId))
            .DistinctBy(member => member.UserId)
            .ToList() ?? [];

        var parallelOptions = AnalysisParallelism.For(cancellationToken);

        FirstCoveredDay = ResolveFirstCoveredDay(context);

        WholeDialogStatistics = UserMessagesStatistics.FromScope(context.AggregateScope, context);
        UsersStatistics = CalculateUserMessagesStatistics(WholeDialogStatistics, context, parallelOptions);
        ParticipantsStatistics = [.. UsersStatistics.Participants()];

        Users = UsersStatistics
            .Select(stats => stats.User)
            .OfType<User>()
            .DistinctBy(user => user.Id)
            .ToList();

        CommonWords = CommonWords.ForWords(
            WholeDialogStatistics.WordsStatistics.WordsCounts, WholeDialogStatistics.CountStatistics.WordsCount);

        cancellationToken.ThrowIfCancellationRequested();
        ComputeWaveOne(context, pollParticipants ?? ParticipantsStatistics.Count, parallelOptions);
        cancellationToken.ThrowIfCancellationRequested();
        ComputeWaveTwo(context, parallelOptions);
        cancellationToken.ThrowIfCancellationRequested();

        // Reads the wave-two NetworkStructure, so it cannot run inside wave two.
        MemberRoles = new MemberRolesStatistics(
            UsersStatistics, InitiativeStatistics, MonologueStatistics, InteractionNetwork,
            NetworkStructure, SessionCoAttendance, SessionStatistics.SessionsCount, Tells(SourceData.ReplyLinks));
    }

    private static DateTime ResolveFirstCoveredDay(DialogAnalysisContext context)
    {
        var firstMessage = context.OrderedMessages.FirstOrDefault(message => message.IsAuthored) ?? context.OrderedMessages[0];
        var firstMessageDay = context.Configuration.DayBoundary.DayOf(firstMessage.Date);
        return context.Window is { } covered && covered.StartOfPeriod.Date < firstMessageDay
            ? covered.StartOfPeriod.Date
            : firstMessageDay;
    }

    private void ComputeWaveOne(DialogAnalysisContext context, int pollParticipants, ParallelOptions parallelOptions)
    {
        var messages = Messages;
        var orderedMessages = context.OrderedMessages;
        var configuration = Configuration;

        Parallel.Invoke(parallelOptions,
            () => BaseChartStatistics = new ChartStatistics(context),
            () => RapidFireMessaging = new RapidFireMessagingAnalysis(orderedMessages, context.MonologueRuns, Users, configuration),
            () => SessionStatistics = new DialogSessionStatistics(orderedMessages, configuration),
            () => InitiativeStatistics = new InitiativeStatistics(context.InitiativeEvents, Users, configuration),
            () => DailyOpenerStatistics = new DailyOpenerStatistics(orderedMessages, Users, configuration.DayBoundary),
            () => MonologueStatistics = new MonologueStatistics(context.MonologueRuns, Users, configuration),
            () => FollowUps = new FollowUpStatistics(orderedMessages, context.MonologueRuns, Users, configuration.DayBoundary),
            () => ActivitySynchrony = new ActivitySynchronyStatistics(messages),
            () => YearOverYear = new YearOverYearStatistics(context.AggregateScope.AllMessages),
            () => Questions = new DialogQuestionStatistics(context.Replies, Users, configuration.SessionPauseThreshold),
            () => Reciprocity = new ReciprocityStatistics(messages, Users),
            () => SignatureWords = new SignatureWordsStatistics(context.UserScopes, CommonWords),
            () => Forwards = Tells(SourceData.Forwards) ? new ForwardStatistics(messages, Users, Tells(SourceData.ForwardDates)) : null,
            () => InteractionNetwork = new InteractionNetworkStatistics(context.Replies, Users, Tells(SourceData.TextEntities)),
            () => GivenReactions = Tells(SourceData.Reactions) ? new GivenReactionStatistics(context.AggregateScope.AllMessages) : null,
            () => MostReactedMedia = Tells(SourceData.Reactions)
                ? new MostReactedMediaStatistics(context.AggregateScope.AllMessages, configuration.MediaTypes)
                : null,
            () => Membership = Tells(SourceData.MemberEvents) ? new MembershipStatistics(messages) : null,
            () => Pins = new PinStatistics(messages),
            () => GroupCallInvites = new GroupCallInviteStatistics(messages),
            () => Polls = new PollStatistics(messages, pollParticipants),
            () => ServiceEvents = new ServiceEventStatistics(messages),
            () => InviteGraph = new InviteGraphStatistics(Roster),
            () => ActiveAuthors = new ActiveAuthorsTimeline(messages, configuration.DayBoundary),
            () => InfluenceTimeline = new InfluenceTimeline(context.Replies, Users),
            () => ParticipationConcentration = new ParticipationConcentrationStatistics(UsersStatistics));
    }

    // Modules that consume wave-one results.
    private void ComputeWaveTwo(DialogAnalysisContext context, ParallelOptions parallelOptions)
    {
        var messages = Messages;
        var dayBoundary = Configuration.DayBoundary;

        Parallel.Invoke(parallelOptions,
            () => TrendStatistics = new TrendStatistics(context, Users, SessionStatistics.Sessions),
            () => Eras = new EraStatistics(context, Users, SessionStatistics.Sessions, DialogKind),
            () => ConversationFlow = new ConversationFlowStatistics(SessionStatistics.Sessions, Users),
            () => ResponseLatency = new ResponseLatencyStatistics(SessionStatistics.Sessions, Users),
            () => SessionCoAttendance = new SessionCoAttendanceStatistics(SessionStatistics.Sessions, Users),
            () => Influence = new InfluenceStatistics(messages, Users, InteractionNetwork),
            () => NetworkStructure = new NetworkStructureStatistics(InteractionNetwork, Users),
            () => MemberDynamics = new MemberDynamicsStatistics(
                context.Replies, Users, UsersStatistics, Membership, dayBoundary, Roster, context.Window),
            () => Highlights = new HighlightsStatistics(
                context.AggregateScope.AllMessages, Users, UsersStatistics, SessionStatistics, MonologueStatistics,
                WholeDialogStatistics.WordsStatistics, WholeDialogStatistics.DateStatistics, ActiveAuthors, dayBoundary),
            () => GroupRecords = new GroupRecordsStatistics(
                context.Replies, Users, SessionStatistics, InteractionNetwork, dayBoundary));
    }

    private static List<UserMessagesStatistics> CalculateUserMessagesStatistics(
        UserMessagesStatistics wholeDialogStatistics, DialogAnalysisContext context, ParallelOptions parallelOptions)
    {
        var scopes = context.UserScopes;

        var perUser = new UserMessagesStatistics[scopes.Count - 1];
        Parallel.For(1, scopes.Count, parallelOptions, index =>
            perUser[index - 1] = UserMessagesStatistics.FromScope(scopes[index], context));

        var statistics = new List<UserMessagesStatistics>(scopes.Count) { wholeDialogStatistics };
        statistics.AddRange(perUser);

        return statistics;
    }
}

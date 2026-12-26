using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Do not retain past building a dialog's statistics: the per-message facts pin memory.</summary>
public sealed class DialogAnalysisContext
{
    public IReadOnlyList<Message> OrderedMessages { get; }

    /// <summary>1:1 and same order as <see cref="OrderedMessages"/>.</summary>
    public IReadOnlyList<MessageFacts> Facts { get; }

    /// <summary>[0] is the whole-dialog aggregate with a null <c>User</c>, then one scope per participant. A dialog's
    /// aggregate holds what its participants' scopes do (<see cref="Message.IsAuthored"/>); a channel's, every post.</summary>
    public IReadOnlyList<UserScope> UserScopes { get; }

    public StatisticsConfiguration Configuration { get; }

    /// <summary>Set when the messages are a slice of a longer history; null = first to last message.</summary>
    public TimePeriod? Window { get; }

    public UserScope AggregateScope => UserScopes[0];

    private readonly Lazy<IReadOnlyList<MessageRun>> _monologueRuns;
    private readonly Lazy<IReadOnlyList<InitiativeEvent>> _initiativeEvents;
    private readonly Lazy<IReadOnlyList<GroupCallRecord>> _groupCalls;

    /// <summary>Paired over every message: a call's end may be another member's, outside its starter's scope.</summary>
    public IReadOnlyList<GroupCallRecord> GroupCalls => _groupCalls.Value;

    /// <summary>The single source for monologue rules.</summary>
    public IReadOnlyList<MessageRun> MonologueRuns => _monologueRuns.Value;

    public IReadOnlyList<InitiativeEvent> InitiativeEvents => _initiativeEvents.Value;

    internal ReplyGraph Replies { get; }

    public IReadOnlyList<ReplyPair> ReplyPairs => Replies.Pairs;

    /// <summary>In minutes, keyed by the replier. Per-participant reply speed reads this: a participant's own scope
    /// lacks the originals.</summary>
    public ILookup<string, double> ReplyResponseTimesByAuthor => Replies.ResponseTimesByAuthor;

    private DialogAnalysisContext(
        IReadOnlyList<Message> orderedMessages,
        IReadOnlyList<MessageFacts> facts,
        IReadOnlyList<UserScope> userScopes,
        StatisticsConfiguration configuration,
        TimePeriod? window)
    {
        OrderedMessages = orderedMessages;
        Facts = facts;
        UserScopes = userScopes;
        Configuration = configuration;
        Window = window;

        _monologueRuns = new Lazy<IReadOnlyList<MessageRun>>(() => MonologueDetector.DetectRuns(OrderedMessages));
        _initiativeEvents = new Lazy<IReadOnlyList<InitiativeEvent>>(
            () => InitiativeDetector.Detect(OrderedMessages, Configuration.InitiativeGapThreshold));
        _groupCalls = new Lazy<IReadOnlyList<GroupCallRecord>>(() => GroupCallRecord.Of(OrderedMessages));
        Replies = new ReplyGraph(orderedMessages);
    }

    /// <param name="participantOrder">Lets a slice list its participants as the whole history does; authors it does not
    /// name follow in order of their first message.</param>
    public static DialogAnalysisContext Build(
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration,
        IReadOnlyList<string>? participantOrder = null,
        TimePeriod? window = null,
        ParallelOptions? parallelOptions = null) =>
        Create(messages, users, configuration, participantOrder, window, parallelOptions, aggregateOfPosts: false);

    /// <summary>The single aggregate scope is the channel, its posts with no author among them.</summary>
    public static DialogAnalysisContext ForChannel(
        IReadOnlyCollection<Message> posts, StatisticsConfiguration configuration, ParallelOptions? parallelOptions = null) =>
        Create(posts, [], configuration, participantOrder: null, window: null, parallelOptions, aggregateOfPosts: true);

    private static DialogAnalysisContext Create(
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration,
        IReadOnlyList<string>? participantOrder,
        TimePeriod? window,
        ParallelOptions? parallelOptions,
        bool aggregateOfPosts)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(configuration);

        var orderedMessages = messages.InSentOrder().ToList();
        var facts = MessageFactsBuilder.BuildAll(
            orderedMessages,
            parallelOptions ?? AnalysisParallelism.For(CancellationToken.None),
            configuration.Tells(SourceData.TextEntities));
        var userScopes = BuildScopes(facts, users, participantOrder, aggregateOfPosts);

        return new DialogAnalysisContext(orderedMessages, facts, userScopes, configuration, window);
    }

    private static IReadOnlyList<UserScope> BuildScopes(
        IReadOnlyList<MessageFacts> facts, IReadOnlyCollection<User> users, IReadOnlyList<string>? participantOrder,
        bool aggregateOfPosts)
    {
        var userIdToUser = users.GroupBy(user => user.Id).Select(group => group.First()).ToDictionary(user => user.Id);

        var authoredFacts = new List<MessageFacts>(facts.Count);
        var factsByUser = new Dictionary<string, List<MessageFacts>>(StringComparer.Ordinal);
        var userOrder = new List<string>();
        foreach (var fact in facts)
        {
            if (!fact.Message.IsAuthored)
                continue;

            var userId = fact.Message.FromId;
            authoredFacts.Add(fact);
            if (!factsByUser.TryGetValue(userId, out var userFacts))
            {
                userFacts = [];
                factsByUser[userId] = userFacts;
                userOrder.Add(userId);
            }
            userFacts.Add(fact);
        }

        if (participantOrder is not null)
            userOrder = PinOrder(userOrder, participantOrder);

        // The UI keys per-user dictionaries and chart series by FullName, so shared names would collide and throw.
        var orderedUsers = userOrder
            .Select(userId => userIdToUser.TryGetValue(userId, out var resolved) ? resolved : User.CreateDeleted(userId))
            .ToList();
        DisambiguateDisplayNames(orderedUsers);

        var scopes = new List<UserScope>(userOrder.Count + 1)
        {
            new(user: null, aggregateOfPosts ? facts : authoredFacts),
        };
        for (var index = 0; index < userOrder.Count; index++)
            scopes.Add(new UserScope(orderedUsers[index], factsByUser[userOrder[index]]));

        return scopes;
    }

    private static List<string> PinOrder(List<string> firstAppearanceOrder, IReadOnlyList<string> participantOrder)
    {
        var rankById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < participantOrder.Count; index++)
            rankById.TryAdd(participantOrder[index], index);

        // OrderBy is stable, so the unnamed authors keep their first-appearance order behind the named ones.
        return firstAppearanceOrder
            .OrderBy(userId => rankById.TryGetValue(userId, out var rank) ? rank : int.MaxValue)
            .ToList();
    }

    // A duplicate is replaced by a renamed copy: the caller's User instances are never mutated.
    private static void DisambiguateDisplayNames(IList<User> users)
    {
        var names = new UniqueDisplayNames();

        // A name-less participant is shown "No name · {id}", so that name is theirs before anyone else can take it.
        foreach (var user in users)
            if (user.FullName == user.Id)
                names.Claim(User.NamelessDisplayName(user.Id));

        for (var index = 0; index < users.Count; index++)
        {
            var name = users[index].FullName;
            var unique = names.Claim(name);
            if (unique != name)
                users[index] = users[index] with { FirstName = unique, LastName = string.Empty };
        }
    }
}

using BenchmarkDotNet.Attributes;

using MultiMessengerAnalytics.Benchmarks.Infrastructure;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Benchmarks.Benchmarks;

/// <summary>The shared context and cache are built in the setup, so a module's number is its own work.</summary>
[MemoryDiagnoser]
[RankColumn]
public class DialogStatisticsBenchmark
{
    private BenchmarkData _data = null!;
    private IReadOnlyCollection<Message> _messages = null!;
    private StatisticsConfiguration _configuration = null!;

    private DialogAnalysisContext _context = null!;
    private IReadOnlyList<Message> _orderedMessages = null!;
    private MessagesCache _aggregateCache = null!;

    // The modules get the authors the context resolved, as in the pipeline, not the raw user list.
    private IReadOnlyCollection<User> _participants = null!;

    private IReadOnlyList<DialogSession> _sessions = null!;
    private DialogSessionStatistics _sessionStatistics = null!;
    private MonologueStatistics _monologueStatistics = null!;
    private DateStatistics _allDateStatistics = null!;
    private IReadOnlyList<UserMessagesStatistics> _usersStatistics = null!;
    private ActiveAuthorsTimeline _activeAuthors = null!;

    [GlobalSetup]
    public void Setup()
    {
        _data = BenchmarkDataLoader.Load();
        _messages = _data.Messages;
        _configuration = new StatisticsConfiguration();

        _context = DialogAnalysisContext.Build(_messages, _data.Users, _configuration);
        _orderedMessages = _context.OrderedMessages;
        _participants = _context.UserScopes.Select(scope => scope.User).OfType<User>().ToList();

        // Forced here so no benchmark is charged this lazy shared work just for running first.
        _ = _context.MonologueRuns;
        _ = _context.InitiativeEvents;
        _ = _context.ReplyResponseTimesByAuthor;

        _aggregateCache = BuildAggregateCache();

        _sessionStatistics = new DialogSessionStatistics(_orderedMessages, _configuration);
        _sessions = _sessionStatistics.Sessions;
        _monologueStatistics = new MonologueStatistics(_context.MonologueRuns, _participants, _configuration);
        _allDateStatistics = new DateStatistics(_aggregateCache, _configuration.DayBoundary, _context.Window);
        _usersStatistics = CalculateAllUserMessagesStatistics();
        _activeAuthors = new ActiveAuthorsTimeline(_messages, _configuration.DayBoundary);

        Console.WriteLine($"Loaded {_messages.Count} messages from dialog '{_data.DialogName}'");
        Console.WriteLine($"Users: {_data.Users.Count}, participants: {_participants.Count}");
    }

    [Benchmark(Description = "Full DialogStatistics")]
    public DialogAnalysisResult CalculateDialogStatistics()
    {
        return new DialogAnalysisResult(
            _data.DialogId,
            _data.DialogName,
            _messages,
            _data.Users,
            _configuration,
            DialogKind.Private);
    }

    [Benchmark(Description = "DialogAnalysisContext (sort + tokenize + scopes)")]
    public DialogAnalysisContext BuildContext()
    {
        return DialogAnalysisContext.Build(_messages, _data.Users, _configuration);
    }

    [Benchmark(Description = "MessagesCache: whole-dialog word counts")]
    public MessagesCache BuildMessagesCache()
    {
        return BuildAggregateCache();
    }

    [Benchmark(Description = "ChartStatistics")]
    public ChartStatistics CalculateChartStatistics()
    {
        return new ChartStatistics(_context);
    }

    [Benchmark(Description = "RapidFireMessagingAnalysis")]
    public RapidFireMessagingAnalysis CalculateRapidFireMessagingAnalysis()
    {
        return new RapidFireMessagingAnalysis(_orderedMessages, _context.MonologueRuns, _participants, _configuration);
    }

    [Benchmark(Description = "UserMessagesStatistics: whole-dialog aggregate")]
    public UserMessagesStatistics CalculateUserMessagesStatisticsAll()
    {
        return UserMessagesStatistics.FromScope(_context.AggregateScope, _context);
    }

    [Benchmark(Description = "CountStatistics")]
    public CountStatistics CalculateCountStatistics()
    {
        return new CountStatistics(_aggregateCache, _configuration);
    }

    [Benchmark(Description = "MediaStatistics")]
    public MediaStatistics CalculateMediaStatistics()
    {
        return new MediaStatistics(_aggregateCache);
    }

    [Benchmark(Description = "WordsStatistics")]
    public WordsStatistics CalculateWordsStatistics()
    {
        return new WordsStatistics(_aggregateCache);
    }

    [Benchmark(Description = "DateStatistics")]
    public DateStatistics CalculateDateStatistics()
    {
        return new DateStatistics(_aggregateCache, _configuration.DayBoundary, _context.Window);
    }

    [Benchmark(Description = "WritingAnalysis")]
    public WritingAnalysis CalculateWritingAnalysis()
    {
        return new WritingAnalysis(_aggregateCache);
    }

    [Benchmark(Description = "DialogSessionStatistics")]
    public DialogSessionStatistics CalculateDialogSessionStatistics()
    {
        return new DialogSessionStatistics(_orderedMessages, _configuration);
    }

    [Benchmark(Description = "TrendStatistics (over time)")]
    public TrendStatistics CalculateTrendStatistics()
    {
        return new TrendStatistics(_context, _participants, _sessions);
    }

    [Benchmark(Description = "InitiativeStatistics")]
    public InitiativeStatistics CalculateInitiativeStatistics()
    {
        return new InitiativeStatistics(_context.InitiativeEvents, _participants, _configuration);
    }

    [Benchmark(Description = "ConversationFlowStatistics")]
    public ConversationFlowStatistics CalculateConversationFlowStatistics()
    {
        return new ConversationFlowStatistics(_sessions, _participants);
    }

    [Benchmark(Description = "DailyOpenerStatistics")]
    public DailyOpenerStatistics CalculateDailyOpenerStatistics()
    {
        return new DailyOpenerStatistics(_orderedMessages, _participants, _configuration.DayBoundary);
    }

    [Benchmark(Description = "MonologueStatistics")]
    public MonologueStatistics CalculateMonologueStatistics()
    {
        return new MonologueStatistics(_context.MonologueRuns, _participants, _configuration);
    }

    [Benchmark(Description = "ActivitySynchronyStatistics")]
    public ActivitySynchronyStatistics CalculateActivitySynchronyStatistics()
    {
        return new ActivitySynchronyStatistics(_messages);
    }

    [Benchmark(Description = "YearOverYearStatistics")]
    public YearOverYearStatistics CalculateYearOverYearStatistics()
    {
        return new YearOverYearStatistics(_messages);
    }

    [Benchmark(Description = "DialogQuestionStatistics")]
    public DialogQuestionStatistics CalculateDialogQuestionStatistics()
    {
        return new DialogQuestionStatistics(_orderedMessages, _participants, _configuration.SessionPauseThreshold);
    }

    [Benchmark(Description = "ReciprocityStatistics")]
    public ReciprocityStatistics CalculateReciprocityStatistics()
    {
        return new ReciprocityStatistics(_messages, _participants);
    }

    [Benchmark(Description = "HighlightsStatistics")]
    public HighlightsStatistics CalculateHighlightsStatistics()
    {
        return new HighlightsStatistics(
            _messages, _participants, _usersStatistics, _sessionStatistics, _monologueStatistics,
            _usersStatistics[0].WordsStatistics, _allDateStatistics, _activeAuthors, _configuration.DayBoundary);
    }

    // Sequential, so it reports the total work rather than the pipeline's parallel wall time.
    [Benchmark(Description = "UserMessagesStatistics: aggregate + per-user")]
    public IReadOnlyList<UserMessagesStatistics> CalculateAllUserMessagesStatistics()
    {
        return _context.UserScopes
            .Select(scope => UserMessagesStatistics.FromScope(scope, _context))
            .ToList();
    }

    // The word counts are the cache's lazy share of the work its modules split between them.
    private MessagesCache BuildAggregateCache()
    {
        var cache = new MessagesCache(_context.AggregateScope);
        _ = cache.WordCounts;
        return cache;
    }
}

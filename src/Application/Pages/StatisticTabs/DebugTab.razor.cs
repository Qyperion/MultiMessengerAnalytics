using AntDesign;
using AntDesign.TableModels;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Debug;
using MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class DebugTabComponent : StatisticsTabBase
{
    protected const int PageSize = StatisticsDisplayConstants.Tables.ChatDebugPageSize;

    protected bool TextOnly { get; set; } = true;
    protected string? SelectedUserId { get; set; }
    protected string? SearchText { get; set; }
    protected DebugView View { get; set; } = DebugView.Messages;
    protected InitialCaseFilter CaseFilter { get; set; } = InitialCaseFilter.All;

    protected int Total { get; private set; }
    protected int PageIndex { get; private set; } = 1;
    protected IReadOnlyList<MessageParseDebugInfo> PageRows { get; private set; } = [];
    protected IReadOnlyList<SentenceDebugRow> SentencePageRows { get; private set; } = [];

    protected MessageParseSummary Summary { get; private set; } = MessageParseSummary.Empty;

    /// <summary>Computed before the case filter.</summary>
    protected CaseBreakdown CaseStats { get; private set; } = CaseBreakdown.Empty;

    protected string UppercasePercentText => CaseStats.UppercasePercentOfLetters.ToString("0.##", CultureInfo.InvariantCulture);

    private IReadOnlyList<MessageParseDebugInfo> _filtered = [];
    private IReadOnlyList<SentenceDebugRow> _filteredSentences = [];

    private QueryModel<MessageParseDebugInfo>? _messageQuery;
    private QueryModel<SentenceDebugRow>? _sentenceQuery;

    private IReadOnlyList<MessageParseDebugInfo> AllRows =>
        GetOrCompute(nameof(AllRows), () => MessageParseDebug.Build(Statistics.Messages, Statistics.Configuration));

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        ApplyFilters();
    }

    protected void ApplyFilters()
    {
        IEnumerable<MessageParseDebugInfo> baseQuery = AllRows;

        if (TextOnly)
            baseQuery = baseQuery.Where(row => row.IsText);

        if (!string.IsNullOrEmpty(SelectedUserId))
            baseQuery = baseQuery.Where(row => row.FromId == SelectedUserId);

        var baseRows = baseQuery.ToList();
        PageIndex = 1;

        if (View == DebugView.Sentences)
            ApplySentenceFilters(baseRows);
        else
            ApplyMessageFilters(baseRows);
    }

    private void ApplyMessageFilters(List<MessageParseDebugInfo> baseRows)
    {
        IEnumerable<MessageParseDebugInfo> query = baseRows;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var needle = SearchText.Trim();
            query = query.Where(row => row.Text.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        var searched = query.ToList();
        CaseStats = CaseBreakdown.From(searched.Select(row => row.FirstChar));

        _filtered = searched.Where(row => CaseFilter.Matches(row.FirstChar)).ToList();
        Total = _filtered.Count;
        Summary = MessageParseSummary.Of(_filtered);
        UpdatePage();
    }

    private void ApplySentenceFilters(List<MessageParseDebugInfo> baseRows)
    {
        var needle = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();

        var sentenceRows = new List<SentenceDebugRow>();
        foreach (var row in baseRows)
        {
            foreach (var sentence in row.Sentences)
            {
                if (needle is not null && !sentence.Contains(needle, StringComparison.OrdinalIgnoreCase))
                    continue;

                sentenceRows.Add(new SentenceDebugRow(sentenceRows.Count, row.Date, row.FromId, sentence, row.Text));
            }
        }

        CaseStats = CaseBreakdown.From(sentenceRows.Select(s => s.Sentence));

        _filteredSentences = sentenceRows.Where(s => CaseFilter.Matches(s.Sentence)).ToList();
        Total = _filteredSentences.Count;
        UpdateSentencePage();
    }

    protected void OnMessageQuery(QueryModel<MessageParseDebugInfo> query)
    {
        _messageQuery = query;
        PageIndex = query.PageIndex;
        UpdatePage();
    }

    protected void OnSentenceQuery(QueryModel<SentenceDebugRow> query)
    {
        _sentenceQuery = query;
        PageIndex = query.PageIndex;
        UpdateSentencePage();
    }

    /// <summary>Each view renders a fresh table instance, so sort state must reset.</summary>
    protected void OnViewChanged()
    {
        _messageQuery = null;
        _sentenceQuery = null;
        ApplyFilters();
    }

    private void UpdatePage() => PageRows = PageOf(_filtered, _messageQuery);

    private void UpdateSentencePage() => SentencePageRows = PageOf(_filteredSentences, _sentenceQuery);

    private List<TRow> PageOf<TRow>(IReadOnlyList<TRow> rows, QueryModel<TRow>? query)
    {
        var sorted = query?.ExecuteQuery(rows.AsQueryable()) ?? rows.AsQueryable();
        return [.. sorted.Skip((PageIndex - 1) * PageSize).Take(PageSize)];
    }

    protected static string FirstCharOf(string text) =>
        string.IsNullOrEmpty(text) ? string.Empty : text[0].ToString();

    protected static TagColor CaseTagColor(string text) => text.ClassifyFirstChar() switch
    {
        InitialCharClass.Uppercase => TagColor.Green,
        InitialCharClass.Lowercase => TagColor.Volcano,
        _ => TagColor.Default,
    };
}

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.MessagesSearching;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public sealed class MessageSearchState(int pageSize, Func<MessageViewModel, string> contextTitleOf)
{
    // Blazor reuses a tab across conversation switches, so the search starts over for each new analysis.
    private object? _analysis;

    public int PageSize => pageSize;

    public TextSearchOptions TextSearchOptions { get; private set; } = new();
    public MediaSearchOptions MediaSearchOptions { get; private set; } = new();

    public SearchResults TextResults { get; } = new(pageSize);
    public SearchResults MediaResults { get; } = new(pageSize);

    public SearchContext ContextPanel { get; } = new(contextTitleOf);

    /// <summary>Grows each time the text form's date range is set from outside the form, so the form can build its
    /// picker anew: AntDesign's RangePicker keeps a date typed into it over a value set from outside.</summary>
    public int TextDateRangeRevision { get; private set; }

    public IEnumerable<string> SelectedMediaTypes
    {
        get;
        set
        {
            field = value;

            var mediaTypes = BaseSearchOptions.ParseAll<MediaType>(value);
            TextSearchOptions.ContainMediaTypes = mediaTypes;
            MediaSearchOptions.ContainMediaTypes = mediaTypes;
        }
    } = [];

    public bool ResetFor(object analysis)
    {
        if (ReferenceEquals(_analysis, analysis))
            return false;

        _analysis = analysis;
        TextSearchOptions = new TextSearchOptions();
        MediaSearchOptions = new MediaSearchOptions();
        SelectedMediaTypes = [];

        TextResults.Clear();
        MediaResults.Clear();
        ContextPanel.Close();
        return true;
    }

    public void ResetText()
    {
        TextSearchOptions = new TextSearchOptions();
        SelectedMediaTypes = [];
        TextResults.Clear();
        ContextPanel.Close();
    }

    public void ResetMedia()
    {
        MediaSearchOptions = new MediaSearchOptions();
        SelectedMediaTypes = [];
        MediaResults.Clear();
        ContextPanel.Close();
    }

    public string? RunText(IReadOnlyCollection<Message> messages, Func<MessageWithHighlightings, MessageViewModel> toView) =>
        Run(TextResults, TextSearchOptions.ToTextMessagesSearchOptions(), messages, toView);

    /// <summary>Puts <paramref name="days"/> into the form's date range, as if picked there, and runs the text search again.</summary>
    public string? RunTextWithin(
        SearchedDays days, IReadOnlyCollection<Message> messages, Func<MessageWithHighlightings, MessageViewModel> toView)
    {
        TextSearchOptions.DateRange = days.ToDateRange();
        TextDateRangeRevision++;
        return RunText(messages, toView);
    }

    public string? RunMedia(IReadOnlyCollection<Message> messages, Func<MessageWithHighlightings, MessageViewModel> toView) =>
        Run(MediaResults, MediaSearchOptions.ToMediaMessagesSearchOptions(), messages, toView);

    public void ShowTextContext(MessageViewModel message) => ContextPanel.Open(TextResults, message);

    public void ShowMediaContext(MessageViewModel message) => ContextPanel.Open(MediaResults, message);

    /// <returns>The error to show for a regular expression that cannot run; null otherwise.</returns>
    public string? Run(
        SearchResults results,
        MessagesSearchOptions options,
        IReadOnlyCollection<Message> messages,
        Func<MessageWithHighlightings, MessageViewModel> toView)
    {
        ContextPanel.Close();
        try
        {
            var hits = MessagesSeekerProvider.GetMessagesSeeker(options).FilterMessages(messages);
            results.Show(hits.Select(toView).ToList(), new SearchedDays(options.FirstDay, options.LastDay));
            return null;
        }
        catch (Exception exception) when (RegexSearchErrorText.Describe(exception) is { } problem)
        {
            results.Clear();
            return problem;
        }
    }
}

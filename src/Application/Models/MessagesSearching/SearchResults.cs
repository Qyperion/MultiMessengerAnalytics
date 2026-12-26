using AntDesign.TableModels;

using MultiMessengerAnalytics.Application.Models.Messages;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public sealed class SearchResults(int pageSize)
{
    private IReadOnlyList<MessageViewModel> _hits = [];
    private QueryModel<MessageViewModel>? _query;

    public bool Performed { get; private set; }

    public int Total => _hits.Count;

    public bool HasSenders { get; private set; }

    public int PageIndex { get; private set; } = 1;

    public IReadOnlyList<MessageViewModel> Page { get; private set; } = [];

    public IReadOnlyList<MessageViewModel> Ordered { get; private set; } = [];

    /// <summary>The same list until the next search, whatever the table's order or page.</summary>
    public IReadOnlyList<MessageViewModel> Hits => _hits;

    /// <summary>The date range of the search that found <see cref="Hits"/>: the form's picker may have changed since.</summary>
    public SearchedDays Days { get; private set; }

    public void Show(IReadOnlyList<MessageViewModel> hits, SearchedDays days = default)
    {
        _hits = hits;
        Days = days;
        HasSenders = hits.Any(hit => !string.IsNullOrEmpty(hit.SenderName));
        PageIndex = 1;
        Performed = true;
        Reorder();
    }

    public void Apply(QueryModel<MessageViewModel> query)
    {
        _query = query;
        PageIndex = query.PageIndex;
        Reorder();
    }

    public void Clear()
    {
        _hits = [];
        Days = default;
        HasSenders = false;
        _query = null;
        PageIndex = 1;
        Performed = false;
        Reorder();
    }

    public void TurnToPageOf(int position)
    {
        PageIndex = position / pageSize + 1;
        Page = Slice();
    }

    private void Reorder()
    {
        Ordered = (_query?.ExecuteQuery(_hits.AsQueryable()) ?? _hits.AsQueryable()).ToList();
        Page = Slice();
    }

    private List<MessageViewModel> Slice() => Ordered.Skip((PageIndex - 1) * pageSize).Take(pageSize).ToList();
}

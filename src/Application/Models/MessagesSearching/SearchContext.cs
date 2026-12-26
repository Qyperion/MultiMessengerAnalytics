using MultiMessengerAnalytics.Application.Models.Messages;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public sealed class SearchContext(Func<MessageViewModel, string> titleOf)
{
    private SearchResults? _results;

    public MessageViewModel? Message { get; private set; }

    public ConversationTarget? Target { get; private set; }

    public int MatchNumber => Position + 1;

    public int MatchCount => _results?.Total ?? 0;

    private int Position => _results is { } results && Message is { } message ? IndexOf(results.Ordered, message) : -1;

    public MessageViewModel? MessageIn(SearchResults results) => ReferenceEquals(_results, results) ? Message : null;

    public void Open(SearchResults results, MessageViewModel message)
    {
        _results = results;
        Message = message;
        Target = new ConversationTarget(message.Source.MessageId, titleOf(message), message.Highlightings);
    }

    public void Previous() => Step(-1);

    public void Next() => Step(1);

    public void Close()
    {
        _results = null;
        Message = null;
        Target = null;
    }

    public bool CloseIfOpen()
    {
        if (Target is null)
            return false;

        Close();
        return true;
    }

    private void Step(int step)
    {
        int current = Position;
        if (_results is not { } results || current < 0)
            return;

        int next = current + step;
        if (next < 0 || next >= results.Ordered.Count)
            return;

        Open(results, results.Ordered[next]);
        results.TurnToPageOf(next);
    }

    private static int IndexOf(IReadOnlyList<MessageViewModel> messages, MessageViewModel message)
    {
        for (int position = 0; position < messages.Count; position++)
            if (ReferenceEquals(messages[position], message))
                return position;
        return -1;
    }
}

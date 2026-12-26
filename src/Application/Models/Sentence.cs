namespace MultiMessengerAnalytics.Application.Models;

public enum SentenceFragmentKind
{
    Text,
    Subject,
    Emphasis,
}

/// <param name="SubjectKey">The id of the member a takeaway's subject names; a signal's only subject is its own chat.</param>
public sealed record SentenceFragment(SentenceFragmentKind Kind, string Text, string? SubjectKey = null)
{
    public static implicit operator SentenceFragment(string text) => new(SentenceFragmentKind.Text, text);

    public static SentenceFragment Strong(string text) => new(SentenceFragmentKind.Emphasis, text);
}

public abstract record Sentence(IReadOnlyList<SentenceFragment> Fragments)
{
    public string Text => string.Concat(Fragments.Select(fragment => fragment.Text));
}

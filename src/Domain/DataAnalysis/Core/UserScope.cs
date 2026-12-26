using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Shares <see cref="MessageFacts"/> with the other scopes: a message is tokenized once.</summary>
public sealed class UserScope
{
    /// <summary><see langword="null"/> for the whole-dialog aggregate.</summary>
    public User? User { get; }

    /// <summary>All message kinds, chronological.</summary>
    public IReadOnlyList<MessageFacts> Facts { get; }

    public IReadOnlyList<Message> AllMessages { get; }

    public IReadOnlyList<MessageFacts> TextFacts { get; }

    private readonly Lazy<LengthHistograms> _lengths;

    /// <summary>Built once, for the scope's counts and its charts alike.</summary>
    internal LengthHistograms Lengths => _lengths.Value;

    internal UserScope(User? user, IReadOnlyList<MessageFacts> facts)
    {
        User = user;
        Facts = facts;

        var allMessages = new List<Message>(facts.Count);
        var textFacts = new List<MessageFacts>();
        foreach (var fact in facts)
        {
            allMessages.Add(fact.Message);
            if (fact.IsText)
                textFacts.Add(fact);
        }

        AllMessages = allMessages;
        TextFacts = textFacts;
        _lengths = new Lazy<LengthHistograms>(() => LengthHistograms.Of(textFacts));
    }
}

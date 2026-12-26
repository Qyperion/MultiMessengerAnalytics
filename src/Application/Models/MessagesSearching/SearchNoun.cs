namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public sealed record SearchNoun(string Singular, string AuthorsLabel, string AuthorsPlaceholder, string SenderTitle)
{
    public static SearchNoun Message { get; } = new("message", "Sender", "Any sender", "Sender");
    public static SearchNoun Post { get; } = new("post", "Author", "Any author", "Author");
    public static SearchNoun Call { get; } = new("call", "Sender", "Any sender", "Sender");

    public string MinLengthLabel => $"Min {Singular} length, chars";
    public string MaxLengthLabel => $"Max {Singular} length, chars";
    public string SearchButton => $"Search {Singular}s";
    public string NotFound => $"No {Singular}s match these filters.";

    public string Prompt => $"Pick filters and press {SearchButton}. An empty field does not filter.";
}

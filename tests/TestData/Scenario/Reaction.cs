namespace MultiMessengerAnalytics.TestData.Scenario;

/// <param name="Emoji">An ordinary emoji; for a custom one, what a format writes in its place.</param>
/// <param name="By">Those the reaction names.</param>
/// <param name="LastAtUtc">When the last of them reacted.</param>
public sealed record Reaction(string Emoji, IReadOnlyList<Person> By, DateTime LastAtUtc)
{
    /// <summary>Set for a custom emoji: the picture's id.</summary>
    public long? CustomEmojiId { get; init; }

    /// <summary>Those who reacted but are not named, as in a channel or a large group.</summary>
    public int Unnamed { get; init; }

    public int Count => By.Count + Unnamed;
}

namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>One of the places the same file can be made in: each gives a whole file, never a part of one. In
/// <see cref="Steps"/> and <see cref="Notes"/> the words between two pairs of asterisks are set in bold.</summary>
public sealed record FileImportPlace
{
    /// <summary>What the switch between the places calls it.</summary>
    public required string Title { get; init; }

    public required IReadOnlyList<string> Steps { get; init; }

    /// <summary>What holds only for a file made here.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];
}

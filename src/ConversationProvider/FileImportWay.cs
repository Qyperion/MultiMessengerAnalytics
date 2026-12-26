namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>One of the places the files of an export are made in, each file a part of the export. In <see cref="Intro"/>
/// and <see cref="Steps"/> the words between two pairs of asterisks are set in bold.</summary>
public sealed record FileImportWay
{
    /// <summary>The number by which <see cref="AuthProviders.FileImportSummary.Parts"/> names this place's file.</summary>
    public required int Part { get; init; }

    /// <summary>What the file holds: the heading over its steps and its name among the parts an import holds.</summary>
    public required string Title { get; init; }

    /// <summary>One sentence naming the file, for the file step that asks for it alone.</summary>
    public required string Intro { get; init; }

    /// <summary>The button that asks for this file once another part is in.</summary>
    public required string AddLabel { get; init; }

    /// <summary>A sentence on what an import lacks while this file is not in it.</summary>
    public required string Absent { get; init; }

    /// <summary>Empty when the steps are given in <see cref="Places"/>.</summary>
    public IReadOnlyList<string> Steps { get; init; } = [];

    /// <inheritdoc cref="FileImportGuide.Places"/>
    public IReadOnlyList<FileImportPlace> Places { get; init; } = [];
}

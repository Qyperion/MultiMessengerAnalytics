using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Which files of an export of several an import holds, by the names its guide gives them.</summary>
/// <param name="Titles">Of the parts the import holds, in the guide's order.</param>
/// <param name="Absent">The places whose files the import lacks.</param>
/// <param name="Note">What is missing and what was joined, in sentences; empty when neither is.</param>
public sealed record FileImportParts(IReadOnlyList<string> Titles, IReadOnlyList<FileImportWay> Absent, string Note);

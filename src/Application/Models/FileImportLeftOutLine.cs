namespace MultiMessengerAnalytics.Application.Models;

/// <param name="FileName">With the file's place among those chosen when another of them has the same name.</param>
/// <param name="Reason">A sentence or more on why the file is not taken.</param>
public sealed record FileImportLeftOutLine(string FileName, string Reason);

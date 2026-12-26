using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="AccountName">Null for rows of a session whose record is already gone.</param>
public sealed record ImportedExportViewModel(string SessionId, string? AccountName, int RowsCount, ByteSize StoredSize)
{
    public string Label => AccountName is { } name ? $"{name} · {SessionId}" : SessionId;
}

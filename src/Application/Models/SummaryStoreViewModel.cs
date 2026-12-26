using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Application.Models;

public class SummaryStoreViewModel
{
    public string Label { get; set; } = string.Empty;
    public string StoreName { get; set; } = string.Empty;
    public int EntriesCount { get; set; }
    public ByteSize StoredSize { get; set; }
    public bool IsEmpty => EntriesCount == 0;
}

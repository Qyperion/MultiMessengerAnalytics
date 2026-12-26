namespace MultiMessengerAnalytics.Domain.Models;

public record ForwardInfo
{
    /// <summary>Empty when the source is a chat/channel or hidden.</summary>
    public string SourceUserId { get; set; } = string.Empty;

    /// <summary>Empty when the peer was not resolvable at download time.</summary>
    public string SourceName { get; set; } = string.Empty;

    /// <summary>Projected into the same zone as <see cref="Message.Date"/>.</summary>
    public DateTime OriginalDate { get; set; }
}

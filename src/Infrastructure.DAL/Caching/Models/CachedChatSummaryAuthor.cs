using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryAuthor
{
    [ProtoMember(1)] public string Id { get; set; } = string.Empty;
    [ProtoMember(2)] public string Name { get; set; } = string.Empty;
    [ProtoMember(3)] public int MessagesCount { get; set; }
    [ProtoMember(4)] public bool IsBot { get; set; }

    public static CachedChatSummaryAuthor FromAuthor(ChatSummaryAuthor author) => new()
    {
        Id = author.Id,
        Name = author.Name,
        MessagesCount = author.MessagesCount,
        IsBot = author.IsBot,
    };

    public ChatSummaryAuthor ToAuthor() => new()
    {
        Id = Id,
        Name = Name,
        MessagesCount = MessagesCount,
        IsBot = IsBot,
    };
}

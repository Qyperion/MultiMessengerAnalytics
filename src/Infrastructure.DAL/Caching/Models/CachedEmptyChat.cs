using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedEmptyChat
{
    [ProtoMember(1)] public DialogKind DialogKind { get; set; }
    [ProtoMember(2)] public string? DialogId { get; set; }
    [ProtoMember(3)] public string? LastMessageId { get; set; }
    [ProtoMember(4)] public DateTime? LastMessageDate { get; set; }
    [ProtoMember(5)] public string? ContentStamp { get; set; }
    [ProtoMember(6)] public string? ZonesKey { get; set; }

    public static CachedEmptyChat FromMark(EmptyChatMark mark) => new()
    {
        DialogKind = mark.DialogKind,
        DialogId = mark.DialogId,
        LastMessageId = mark.LastMessageId,
        LastMessageDate = mark.LastMessageDate,
        ContentStamp = mark.ContentStamp,
        ZonesKey = mark.ZonesKey,
    };

    public EmptyChatMark ToMark() => new(DialogKind, DialogId ?? string.Empty, LastMessageId, LastMessageDate, ContentStamp, ZonesKey);
}

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public record DialogId : IComparable<DialogId>
{
    [ProtoMember(1)] public string Id { get; set; } = string.Empty;

    public static implicit operator string(DialogId dialogId) => dialogId.Id;
    public static implicit operator DialogId(string id) => new() { Id = id };

    public override string ToString() => Id;

    public static bool operator <(DialogId? left, DialogId? right) => Comparer<DialogId>.Default.Compare(left, right) < 0;
    public static bool operator >(DialogId? left, DialogId? right) => Comparer<DialogId>.Default.Compare(left, right) > 0;
    public static bool operator <=(DialogId? left, DialogId? right) => Comparer<DialogId>.Default.Compare(left, right) <= 0;
    public static bool operator >=(DialogId? left, DialogId? right) => Comparer<DialogId>.Default.Compare(left, right) >= 0;

    public int CompareTo(DialogId? other)
    {
        if (ReferenceEquals(this, other)) return 0;
        if (other is null) return 1;

        return string.Compare(Id, other.Id, StringComparison.Ordinal);
    }
}

using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

[ProtoContract(SkipConstructor = true)]
public record DtoUser : IHasPhoto
{
    /// <summary>What a messenger calls an account its owner deleted, which has no name left.</summary>
    public const string DeletedAccountName = "Deleted Account";

    [ProtoMember(1)] public UserId Id { get; set; } = string.Empty;
    [ProtoMember(2)] public bool IsBot { get; set; }
    [ProtoMember(3)] public string FirstName { get; set; } = string.Empty;
    [ProtoMember(4)] public string LastName { get; set; } = string.Empty;

    /// <summary>Without the "@"; providers write empty, never null.</summary>
    [ProtoMember(5)] public string? UserName { get; set; }
    [ProtoMember(6)] public string Phone { get; set; } = string.Empty;
    [ProtoMember(7)] public DtoPhoto? Photo { get; set; }

    /// <summary><see langword="null"/>/"0" for a contact peer that can resolve without one.</summary>
    [ProtoMember(8)] public string? AccessHash { get; set; }

    public string FullName => PersonName.Join(FirstName, LastName);
}

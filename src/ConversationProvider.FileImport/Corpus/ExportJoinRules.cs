using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>A format's own part of joining a repeat sign-in to an earlier session.</summary>
/// <param name="OwnerInto">The user the joining owner becomes in the earlier corpus.</param>
/// <param name="ZoneChange">Null for a format whose times carry their own zone.</param>
internal sealed record ExportJoinRules(Func<ImportedOwner, ImportedOwner, DtoUser> OwnerInto, ExportZoneChange? ZoneChange)
{
    public static ExportJoinRules Default { get; } = new((joining, _) => joining.User, ZoneChange: null);
}

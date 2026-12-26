using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

/// <summary>A sign-in reads its file with no account to go by, so the id of its owner is the file's: Web's, a profile's,
/// or a picked author's, and its times are read in the zone of the sign-in page. One that is of an earlier session's
/// account joins it, its owner's messages written under that session's id and its times read anew in that session's
/// zone.</summary>
public class WhatsAppProviderFactory : FileImportProviderFactory
{
    public override string ProviderName => WhatsAppConversationProviderInfo.Name;

    protected override FileImportDataProvider Open(IConversationProviderCache cache) => new WhatsAppDataProvider(cache);

    protected override bool IsSameAccount(ImportedOwner signedIn, ImportedOwner earlier) => WhatsAppAccount.IsSameAccount(signedIn, earlier);

    protected override DtoUser OwnerInto(ImportedOwner joining, ImportedOwner earlier) => WhatsAppAccount.OwnerInto(joining, earlier);
}

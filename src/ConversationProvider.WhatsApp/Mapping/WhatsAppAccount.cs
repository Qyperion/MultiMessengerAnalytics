using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// Whose a session of WhatsApp files is, as the files before told it. A phone calls its owner by the
/// profile's name, Web by a word for "you", so a session of Web's files alone has an account of its own — the same id
/// in every such session, named "You" — until a phone's file tells the profile's name, which then names the account.
/// Every file writes the owner's messages under the session's id, whatever name the file calls the owner by. The
/// account's id is never a person's: a contact of the same name as the profile, whom Web or a group tells apart from
/// the owner, keeps an id of their own.
/// </summary>
/// <param name="ProfileName">The name a phone's file calls the owner by; null while only Web's files told the owner.</param>
internal sealed record WhatsAppAccount(DtoUser Owner, string? ProfileName)
{
    public const string WebOwnerName = "You";

    // No author's name holds ": ", which ends the name in every line, so no person ever takes these ids.
    private const string WebOwnerKey = "WhatsApp Web: you";
    private const string ProfileKeyPrefix = "WhatsApp account: ";

    public static string WebOwnerId { get; } = ExportIds.Of(WebOwnerKey);

    /// <summary>The account a phone's file names by its profile.</summary>
    public static string IdOfProfile(string profileName) => ExportIds.Of(ProfileKeyPrefix + WhatsAppNames.Normalized(profileName));

    public static DtoUser WebOwner => ExportUsers.OfDisplayName(WebOwnerId, WebOwnerName);

    /// <param name="sessionOwner">The account's own user as the session keeps it; null, or one with no id, when no
    /// file has told it.</param>
    /// <param name="isPicked">The user picked the owner among a group's authors: Web calls the owner by a word for
    /// "you" no list may know, so that name is no profile's until a phone's file tells one.</param>
    public static WhatsAppAccount? Of(DtoUser? sessionOwner, bool isPicked = false)
    {
        if (sessionOwner is not { Id.Id.Length: > 0 })
            return null;

        return new WhatsAppAccount(sessionOwner with { }, IsWebOnly(sessionOwner) || isPicked ? null : sessionOwner.FullName);
    }

    /// <summary>Whether a sign-in joins an earlier session as its account: Web's "you" is of any account; a profile's
    /// name is of a session of Web's files alone, or of the account of that name; an author the user picked is of the
    /// account of that name, since a group of Web may name the owner by a word for "you" no list knows.</summary>
    public static bool IsSameAccount(ImportedOwner signedIn, ImportedOwner earlier)
    {
        if (signedIn.User.Id.Id == earlier.User.Id.Id || IsWebOnly(signedIn.User))
            return true;

        if (IsWebOnly(earlier.User))
            return !signedIn.IsPicked;

        return WhatsAppNames.Normalized(signedIn.User.FullName) == WhatsAppNames.Normalized(earlier.User.FullName);
    }

    /// <summary>The joining owner as the earlier session's account: the account itself where it knows its profile's
    /// name or the joining file names the owner by a word for "you", otherwise the joining owner's name under the
    /// account's id, which then names a session of Web's files alone.</summary>
    public static DtoUser OwnerInto(ImportedOwner joining, ImportedOwner earlier) =>
        IsWebOnly(joining.User) || Of(earlier.User, earlier.IsPicked)?.ProfileName is not null
            ? earlier.User with { }
            : joining.User with { Id = earlier.User.Id };

    private static bool IsWebOnly(DtoUser owner) => owner.Id.Id == WebOwnerId && owner.FullName == WebOwnerName;
}

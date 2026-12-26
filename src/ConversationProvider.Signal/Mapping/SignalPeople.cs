using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>The people of the export. A contact's id is made from its account id (ACI), the one key that stays the same
/// between two exports; the file's recipient numbers hold only within the file. The account itself has no ACI in the
/// file, so its id is made from its name, as Meta's exports make every id.</summary>
internal sealed class SignalPeople
{
    // The name of an account whose export does not name it.
    private const string UnnamedOwner = "You";

    private readonly Dictionary<ulong, DtoUser> _byRecipient = [];
    private readonly Dictionary<string, DtoUser> _byAci = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DtoUser> _strangers = new(StringComparer.Ordinal);
    private readonly Dictionary<ulong, DtoUser> _unlisted = [];
    private readonly HashSet<string> _memberAcis = new(StringComparer.Ordinal);
    private ulong? _selfRecipientId;
    private string? _ownerAci;
    private bool _isOwnerAciSettled;

    public DtoUser Owner { get; private set; } = OwnerOf(null, null, null);

    public void TakeAccount(JsonElement account) =>
        Owner = OwnerOf(account.StringOf("givenName"), account.StringOf("familyName"), account.StringOf("username"));

    public void TakeSelf(ulong recipientId) => _selfRecipientId = recipientId;

    public void TakeContact(ulong recipientId, JsonElement contact)
    {
        var aci = AciOf(contact.BytesOf("aci"));
        var user = ContactOf(recipientId, contact, aci);
        _byRecipient[recipientId] = user;
        if (aci is not null)
            _byAci.TryAdd(aci, user);
    }

    /// <summary>A member a group lists by account id: one no contact carries may be the account's own.</summary>
    public void NoteMember(string aci) => _memberAcis.Add(aci);

    /// <summary>The account's own ACI is the only one a group lists that no contact carries. It is settled before the
    /// first message, which is written at once: a group's members all come before it, its updates and mentions after.</summary>
    public void SettleOwnerAci()
    {
        if (_isOwnerAciSettled)
            return;

        _isOwnerAciSettled = true;
        var uncontacted = _memberAcis.Where(aci => !_byAci.ContainsKey(aci)).Take(2).ToList();
        if (uncontacted.Count == 1)
            _ownerAci = uncontacted[0];
    }

    public DtoUser? ByRecipient(ulong recipientId) =>
        recipientId == _selfRecipientId ? Owner : _byRecipient.GetValueOrDefault(recipientId);

    /// <summary>A number the file lists no recipient for is still someone; their id holds only within this file.</summary>
    public DtoUser AuthorOf(ulong recipientId)
    {
        if (ByRecipient(recipientId) is { } user)
            return user;

        if (!_unlisted.TryGetValue(recipientId, out user))
        {
            user = UserOf(ExportIds.Of(string.Create(CultureInfo.InvariantCulture, $"recipient:{recipientId}")), string.Empty, string.Empty);
            _unlisted[recipientId] = user;
        }

        return user;
    }

    /// <returns>The contact or the account the ACI is of; null for anyone else.</returns>
    public DtoUser? ByAci(string aci) =>
        _byAci.GetValueOrDefault(aci) ?? (string.Equals(aci, _ownerAci, StringComparison.Ordinal) ? Owner : null);

    /// <summary>Someone a group or a mention names by ACI: one with no contact in the file is a person without a name,
    /// as an account that was deleted.</summary>
    public DtoUser MemberOf(string aci)
    {
        if (ByAci(aci) is { } user)
            return user;

        if (!_strangers.TryGetValue(aci, out user))
        {
            user = UserOf(ExportIds.Of(Convert.FromBase64String(aci)), string.Empty, string.Empty);
            _strangers[aci] = user;
        }

        return user;
    }

    /// <summary>The ACI as one form of its base64, so two spellings of the same bytes are one person.</summary>
    public static string? AciOf(byte[]? bytes) => bytes is { Length: > 0 } ? Convert.ToBase64String(bytes) : null;

    /// <summary>What a mention shows: the name, or the id where the name is not known, as the analysis shows such a person.</summary>
    public static string ShownNameOf(DtoUser user) => user.FullName is { Length: > 0 } name ? name : user.Id.Id;

    private DtoUser ContactOf(ulong recipientId, JsonElement contact, string? aci)
    {
        var username = contact.StringOf("username") ?? string.Empty;
        var phone = contact.UInt64Of("e164")?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        var (firstName, lastName) = NameOf(contact, username, phone);

        var id = aci is not null ? ExportIds.Of(Convert.FromBase64String(aci))
            : contact.BytesOf("pni") is { } pni ? ExportIds.Of(pni)
            : ExportIds.Of(FallbackKeyOf(recipientId, username, phone, PersonName.Join(firstName, lastName)));

        return UserOf(id, firstName, lastName) with { UserName = username, Phone = phone };
    }

    // Each kind of key in a namespace of its own, so a phone number never matches a name and no contact takes the id
    // the account's name gives the owner.
    private static string FallbackKeyOf(ulong recipientId, string username, string phone, string name) =>
        phone.Length > 0 ? $"e164:{phone}"
        : username.Length > 0 ? $"username:{username}"
        : name.Length > 0 ? $"name:{name}"
        : string.Create(CultureInfo.InvariantCulture, $"recipient:{recipientId}");

    // As Signal's phone apps show a contact: the nickname the account gave, the name in the phone's address book, the
    // name the person gave themself, the name a contact card someone shared gave them, then the number and the username.
    // Desktop alone puts the address book's nickname before its name and the shared name last.
    private static (string FirstName, string LastName) NameOf(JsonElement contact, string username, string phone)
    {
        if (PartsOf(contact.ObjectOf("nickname")) is { } nickname)
            return nickname;

        if (PartsOf(contact.StringOf("systemGivenName"), contact.StringOf("systemFamilyName")) is { } systemParts)
            return systemParts;

        if (PartsOf(contact.StringOf("systemNickname"), null) is { } systemNickname)
            return systemNickname;

        if (PartsOf(contact.StringOf("profileGivenName"), contact.StringOf("profileFamilyName")) is { } profileParts)
            return profileParts;

        if (PartsOf(contact.ObjectOf("sharedName")) is { } sharedName)
            return sharedName;

        if (phone.Length > 0)
            return ($"+{phone}", string.Empty);

        return (username, string.Empty);
    }

    private static (string FirstName, string LastName)? PartsOf(JsonElement? name) =>
        name is { } value ? PartsOf(value.StringOf("given"), value.StringOf("family")) : null;

    private static (string FirstName, string LastName)? PartsOf(string? given, string? family)
    {
        var first = given?.Trim() ?? string.Empty;
        var last = family?.Trim() ?? string.Empty;
        return first.Length > 0 || last.Length > 0 ? (first, last) : null;
    }

    private static DtoUser OwnerOf(string? given, string? family, string? username)
    {
        var (first, last) = PartsOf(given, family) ?? (username is { Length: > 0 } ? (username, string.Empty) : (UnnamedOwner, string.Empty));
        return UserOf(ExportIds.Of(PersonName.Join(first, last)), first, last) with { UserName = username ?? string.Empty };
    }

    private static DtoUser UserOf(string id, string firstName, string lastName) => new()
    {
        Id = id,
        FirstName = firstName,
        LastName = lastName,
        UserName = string.Empty,
    };
}

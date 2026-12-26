using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

public static class ExportUsers
{
    /// <summary>A person an export knows by one display name: its first word goes to the first name, so the two join
    /// back unchanged.</summary>
    public static DtoUser OfDisplayName(string id, string? displayName)
    {
        var name = (displayName ?? string.Empty).Trim();
        var firstNameEnd = name.IndexOf(' ', StringComparison.Ordinal);

        return new DtoUser
        {
            Id = id,
            FirstName = firstNameEnd < 0 ? name : name[..firstNameEnd],
            LastName = firstNameEnd < 0 ? string.Empty : name[(firstNameEnd + 1)..].TrimStart(),
            UserName = string.Empty,
        };
    }
}

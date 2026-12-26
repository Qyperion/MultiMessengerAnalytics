using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

using System.Text.Json;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Reading;

internal sealed record AccountProfile(string? Name, string? Username);

/// <summary><c>personal_information.json</c>: the account's own name and username, under English keys whatever the
/// language of the export.</summary>
internal static partial class PersonalInformationFile
{
    public static bool IsAt(string entryName) => Path().IsMatch(entryName);

    public static async Task<AccountProfile> ReadAsync(Stream content, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
            return document.RootElement.ItemsOf("profile_user").FirstOrDefault().ObjectOf("string_map_data") is { } fields
                ? new AccountProfile(ValueOf(fields, "Name"), ValueOf(fields, "Username"))
                : new AccountProfile(null, null);
        }
        // The chats alone tell the owner; a broken profile is no reason to refuse them.
        catch (JsonException)
        {
            return new AccountProfile(null, null);
        }
    }

    private static string? ValueOf(JsonElement fields, string name) =>
        fields.ObjectOf(name)?.StringOf("value") is { Length: > 0 } written ? MetaText.Repair(written) : null;

    [GeneratedRegex(@"(?:^|/)personal_information/personal_information\.json$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Path();
}

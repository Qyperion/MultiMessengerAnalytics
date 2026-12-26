using MultiMessengerAnalytics.ConversationProvider;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public sealed class OwnApiIdInput
{
    public const string ApiIdFormat = "The API ID is a number, like 1234567.";
    public const string ApiHashFormat = "The API hash is 32 characters: digits and letters a–f.";
    public const string ApiIdMissing = "Enter the API ID that goes with this hash.";
    public const string ApiHashMissing = "Enter the API hash that goes with this API ID.";

    // WTelegramClient makes the hash the 16-byte session key: anything but 32 hex digits throws there.
    private const int ApiHashLength = 32;

    public string? ApiId { get; set; }

    public string? ApiHash { get; set; }

    public bool IsEmpty => string.IsNullOrWhiteSpace(ApiId) && string.IsNullOrWhiteSpace(ApiHash);

    /// <summary>Both fields empty pass with no credentials: the app's own pair is used.</summary>
    public OwnApiIdCheck Check()
    {
        var apiId = ApiId?.Trim() ?? string.Empty;
        var apiHash = ApiHash?.Trim() ?? string.Empty;
        if (apiId.Length == 0 && apiHash.Length == 0)
            return new OwnApiIdCheck(Credentials: null, ApiIdError: null, ApiHashError: null);

        var parsedId = ParseApiId(apiId);
        var apiIdError = apiId.Length == 0 ? ApiIdMissing
            : parsedId is null ? ApiIdFormat
            : null;
        var apiHashError = apiHash.Length == 0 ? ApiHashMissing
            : !IsApiHash(apiHash) ? ApiHashFormat
            : null;

        return parsedId is { } id && apiHashError is null
            ? new OwnApiIdCheck(new ApiCredentials(id, apiHash), ApiIdError: null, ApiHashError: null)
            : new OwnApiIdCheck(Credentials: null, apiIdError, apiHashError);
    }

    private static int? ParseApiId(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;

    private static bool IsApiHash(string value) => value.Length == ApiHashLength && value.All(char.IsAsciiHexDigit);
}

public readonly record struct OwnApiIdCheck(ApiCredentials? Credentials, string? ApiIdError, string? ApiHashError)
{
    public bool IsValid => ApiIdError is null && ApiHashError is null;
}

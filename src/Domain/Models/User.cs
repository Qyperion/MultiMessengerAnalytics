namespace MultiMessengerAnalytics.Domain.Models;

public record User
{
    public string Id { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    /// <summary>Without the leading "@"; the only key mapping an "@mention" back to a participant.</summary>
    public string? Username { get; set; }

    /// <summary>False also for authors the provider could not resolve: only its own account of the person sets it.</summary>
    public bool IsBot { get; set; }

    /// <summary>For any author the provider could not resolve, not only deleted accounts.</summary>
    public const string DeletedAccountName = "Deleted Account";

    public const string NoName = "No name";

    public static string NamelessDisplayName(string id) => $"{NoName} · {id}";

    public static User CreateDeleted(string userId)
    {
        var nameParts = DeletedAccountName.Split(' ', 2);
        return new() { Id = userId, FirstName = nameParts[0], LastName = nameParts.Length > 1 ? nameParts[1] : string.Empty };
    }

    /// <summary>Falls back to the raw <see cref="Id"/>, so it is never empty for a real participant.</summary>
    public string FullName =>
        string.Join(' ', new[] { FirstName, LastName }.Where(s => !string.IsNullOrEmpty(s))) is { Length: > 0 } name
            ? name
            : Id;
}

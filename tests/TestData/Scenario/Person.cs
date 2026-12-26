namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>Someone of a made-up world. The id is the world's own; a format writes it as far as the format has ids.</summary>
/// <param name="FirstName">Empty, with an empty last name, for someone whose name no one sees, such as a deleted account.</param>
public sealed record Person(long Id, string FirstName, string LastName)
{
    /// <summary>The name others find them by, without the at sign.</summary>
    public string? Username { get; init; }

    public string? Phone { get; init; }

    public bool IsBot { get; init; }

    public bool HasName => FirstName.Length > 0 || LastName.Length > 0;

    public string FullName => LastName.Length == 0 ? FirstName : FirstName.Length == 0 ? LastName : $"{FirstName} {LastName}";
}

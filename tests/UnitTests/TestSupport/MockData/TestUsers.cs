using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class TestUsers
{
    public static List<User> AliceAndBob() =>
    [
        new() { Id = "u1", FirstName = "Alice", LastName = "A" },
        new() { Id = "u2", FirstName = "Bob", LastName = "B" },
    ];

    public static List<User> AliceBobCara() => [.. AliceAndBob(), new() { Id = "u3", FirstName = "Cara", LastName = "C" }];

    public static List<User> Named(params string[] ids) =>
        ids.Select(id => new User { Id = id, FirstName = id.ToUpperInvariant() }).ToList();

    public static List<User> WithHandles(params string[] ids) =>
        ids.Select(id => new User { Id = id, FirstName = id, Username = id }).ToList();
}

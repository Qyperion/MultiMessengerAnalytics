using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>An edge (From, To, Count) is one message by To and Count replies to it by From.</summary>
internal static class ReplyGraphs
{
    public static (List<Message> Messages, List<User> Users) TwoTrianglesBridgedByCd() => Build(
        ["a", "b", "c", "d", "e", "f"],
        ("a", "b", 2), ("b", "a", 2), ("b", "c", 2), ("c", "b", 2), ("a", "c", 2), ("c", "a", 2),
        ("d", "e", 2), ("e", "d", 2), ("e", "f", 2), ("f", "e", 2), ("d", "f", 2), ("f", "d", 2),
        ("c", "d", 1));

    /// <remarks>Without edges every member posts once, so the group has members but no interaction.</remarks>
    public static (List<Message> Messages, List<User> Users) Build(
        string[] userIds, params (string From, string To, int Count)[] edges)
    {
        var users = TestUsers.WithHandles(userIds);
        var messages = new List<Message>();
        var date = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        int nextId = 1;

        if (edges.Length == 0)
            foreach (var id in userIds)
                messages.Add(Post(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), id, date = date.AddMinutes(1)));

        foreach (var (from, to, count) in edges)
        {
            var anchorId = string.Create(CultureInfo.InvariantCulture, $"m{nextId++}");
            messages.Add(Post(anchorId, to, date = date.AddMinutes(1)));
            for (int i = 0; i < count; i++)
                messages.Add(Post(string.Create(CultureInfo.InvariantCulture, $"m{nextId++}"), from, date = date.AddMinutes(1), replyTo: anchorId));
        }

        return (messages, users);
    }

    private static Message Post(string id, string from, DateTime date, string? replyTo = null) =>
        TestMessages.Text(id, from, date, "a short ordinary sentence", replyTo);
}

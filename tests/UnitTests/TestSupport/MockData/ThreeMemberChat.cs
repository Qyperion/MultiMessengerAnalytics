using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>Members u1, u2 and u3 writing 30, 10 and 5 text messages, all in one color.</summary>
internal static class ThreeMemberChat
{
    private static readonly (IReadOnlyList<Message> Messages, List<User> Users) Conversation = TextConversation.Build(30, 10, 5);

    public static readonly IReadOnlyDictionary<string, string> Names = Conversation.Users.ToDictionary(user => user.Id, user => user.FullName);

    public static readonly IReadOnlyDictionary<string, string> Colors = Conversation.Users.ToDictionary(user => user.Id, _ => "#1890ff");

    public static readonly IReadOnlyDictionary<string, int> MessageCounts = new Dictionary<string, int> { ["u1"] = 30, ["u2"] = 10, ["u3"] = 5 };

    public static IReadOnlyList<Message> Messages => Conversation.Messages;

    public static List<User> Users => Conversation.Users;
}

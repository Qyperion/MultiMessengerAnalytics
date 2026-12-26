using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>Participant <c>u{n}</c> writes exactly the n-th requested count of text messages.</summary>
public static class TextConversation
{
    private static readonly string[][] Manners =
    [
        ["Hello there, how are you doing today?", "I think we should meet tomorrow, maybe at noon.", "Sure, that works for me."],
        ["ok", "lol", "yes!!"],
        ["WHAT IS GOING ON", "NO WAY!!!", "call me now"],
        ["😀 nice", "see you 🙂", "great job 👍"],
        ["Well. It depends. We will see.", "The report is ready. Check it.", "Fine."],
    ];

    public static (IReadOnlyList<Message> Messages, List<User> Users) Build(params int[] textMessagesPerUser)
    {
        var users = textMessagesPerUser
            .Select((_, index) => new User
            {
                Id = string.Create(CultureInfo.InvariantCulture, $"u{index + 1}"),
                FirstName = $"User{index + 1}",
            })
            .ToList();

        var messages = new List<Message>(textMessagesPerUser.Sum());
        var date = new DateTime(2024, 1, 1, 9, 0, 0);
        int longest = textMessagesPerUser.DefaultIfEmpty(0).Max();
        for (int round = 0; round < longest; round++)
        {
            for (int index = 0; index < users.Count; index++)
            {
                if (round >= textMessagesPerUser[index])
                    continue;

                var manner = Manners[index % Manners.Length];
                messages.Add(new Message
                {
                    MessageId = string.Create(CultureInfo.InvariantCulture, $"m{messages.Count + 1}"),
                    FromId = users[index].Id,
                    Date = date,
                    Text = manner[round % manner.Length],
                });
                date = date.AddMinutes(3);
            }
        }

        return (messages, users);
    }
}

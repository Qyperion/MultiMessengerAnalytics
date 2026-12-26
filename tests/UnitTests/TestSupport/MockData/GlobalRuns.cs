using MultiMessengerAnalytics.Application.Models.Global;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class GlobalRuns
{
    public static GlobalLoadingProgress Of(params int[] messages) => new(Chats(messages));

    public static GlobalLoadingProgress Of(TimeProvider clock, params int[] messages) => new(Chats(messages), clock);

    private static GlobalRunChat[] Chats(int[] messages) =>
    [
        .. messages.Select((count, index) => new GlobalRunChat
        {
            Selection = new GlobalChatSelection { Id = index.ToString(CultureInfo.InvariantCulture) },
            Name = $"chat {index}",
            PeopleMessagesCount = count,
        }),
    ];
}

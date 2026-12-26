using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The chats the walks open, each named as its list names it.</summary>
public static class WalkSubjects
{
    private static readonly Lazy<World> Small = new(() => WorldGenerator.Create(WorldGenerator.StandardSeed));

    /// <summary>The messenger of the walks' sessions, which sign in with Telegram Desktop's export.</summary>
    public const string Messenger = "Telegram";

    public static World SmallWorld => Small.Value;

    public static string RichChat => WorldGenerator.DailyPartner.FullName;

    public static string LargeGroup => WorldGenerator.LargeGroupName;

    public static string SignedChannel => WorldGenerator.SignedChannelName;

    /// <summary>The chat of every day for years, the chat that went quiet, the chat with oneself and the bot.</summary>
    public static TheoryData<string> PrivateChats =>
    [
        RichChat,
        WorldGenerator.FadedPartner.FullName,
        SmallWorld.Chats.Single(chat => chat.Kind == ChatKind.Self).Name,
        WorldGenerator.Bot.FullName,
    ];

    /// <summary>The groups of 5 and of 30.</summary>
    public static TheoryData<string> Groups => [WorldGenerator.SmallGroupName, LargeGroup];

    /// <summary>The channel that signs its posts and the one that does not.</summary>
    public static TheoryData<string> Channels => [SignedChannel, WorldGenerator.UnsignedChannelName];

    /// <summary>The subjects whose every tab is also opened by its address and turned through each of its switches:
    /// between them they show every tab the other subjects show.</summary>
    public static bool IsWalkedInDepth(string name) => name == RichChat || name == LargeGroup || name == SignedChannel;

    /// <summary>The slices of a period: a chat and a group with several years.</summary>
    public static TheoryData<string> WithYears => [RichChat, LargeGroup];

    public static TheoryData<string> OfEdgeCases => [.. EdgeCases.World().Chats.Select(chat => chat.Name)];

    public static Chat ChatOf(World world, string name)
    {
        ArgumentNullException.ThrowIfNull(world);

        return world.Chats.Single(chat => chat.Name == name);
    }

    public static string StatisticsRoute(Chat chat)
    {
        ArgumentNullException.ThrowIfNull(chat);

        return chat.Kind == ChatKind.Channel ? $"/channels/{chat.Id}/statistics" : $"/dialogs/{chat.Id}/statistics";
    }
}

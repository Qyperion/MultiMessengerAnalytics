using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class MenuKeysTests
{
    private const string PrivateId = "101";
    private const string BotId = "102";
    private const string GroupId = "201";
    private const string UnlistedId = "999";

    private static readonly ConversationDescriptor[] Conversations =
    [
        ConversationDescriptor.FromDialog(new DtoDialog { Id = PrivateId, Recipient = new DtoUser { Id = "u1", FirstName = "Pat" } }),
        ConversationDescriptor.FromDialog(new DtoDialog { Id = BotId, Recipient = new DtoUser { Id = "u2", FirstName = "BotFather", IsBot = true } }),
        ConversationDescriptor.FromChat(new DtoChat { Id = GroupId, Title = "Group One" }),
    ];

    private static ConversationDescriptor? ConversationOf(string id) =>
        Conversations.FirstOrDefault(conversation => conversation.Id == id);

    public static TheoryData<string, string?> Pages => new()
    {
        { AppRoutes.Home, MenuKeys.Home },
        { AppRoutes.Dashboard, MenuKeys.Home },
        { AppRoutes.GlobalStatistics, MenuKeys.GlobalStatistics },
        { AppRoutes.GlobalLoading, MenuKeys.GlobalStatistics },
        { AppRoutes.Dialogs, "dialogs" },
        { AppRoutes.Bots, "bots" },
        { AppRoutes.Groups, "groups" },
        { AppRoutes.Channels, "channels" },
        { AppRoutes.ChannelStatistics("555"), "channels" },
        { AppRoutes.ChannelLoading("555"), "channels" },
        { AppRoutes.DialogStatistics(PrivateId), "dialogs" },
        { AppRoutes.DialogLoading(PrivateId), "dialogs" },
        { AppRoutes.DialogWrapped(PrivateId, 2025), "dialogs" },
        { AppRoutes.DialogStatistics(BotId), "bots" },
        { AppRoutes.DialogLoading(BotId), "bots" },
        { AppRoutes.DialogStatistics(GroupId), "groups" },
        { AppRoutes.DialogWrapped(GroupId), "groups" },
        { AppRoutes.DialogStatistics(UnlistedId), null },
        { AppRoutes.Settings, MenuKeys.Settings },
        { AppRoutes.Glossary, MenuKeys.Glossary },
        { AppRoutes.TelegramApiLog, MenuKeys.TelegramApiLog },
        { AppRoutes.WorkflowLog, MenuKeys.WorkflowLog },
        { AppRoutes.CacheManagement, MenuKeys.CacheManagement },
        { AppRoutes.About, null },
        { AppRoutes.NotFound, null },
        { AppRoutes.Login, null },
        { "/no-such-page", null },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void ActiveOf_FindsTheMenuItemThePageBelongsTo(string path, string? expectedKey)
    {
        // Act
        var key = MenuKeys.ActiveOf(path, ConversationOf);

        // Assert
        key.Should().Be(expectedKey);
    }

    [Theory]
    [InlineData("/Global/Statistics/")]
    [InlineData("/global/statistics/")]
    public void ActiveOf_IgnoresCaseAndATrailingSlash(string path)
    {
        // Act
        var key = MenuKeys.ActiveOf(path, ConversationOf);

        // Assert
        key.Should().Be(MenuKeys.GlobalStatistics);
    }

    [Fact]
    public void ActiveOf_BeforeTheListsArrive_LeavesAChatPageUnhighlighted()
    {
        // Act
        var key = MenuKeys.ActiveOf(AppRoutes.DialogStatistics(GroupId), _ => null);

        // Assert
        key.Should().BeNull();
    }

    [Theory]
    [InlineData(AppRoutes.Settings, true)]
    [InlineData("/diagnostics/telegram/", true)]
    [InlineData(AppRoutes.GlobalLoading, false)]
    [InlineData("/dialogs/101/statistics", false)]
    public void IsItemPage_TellsAMenuItemsOwnPageFromAPageBelowOne(string path, bool expected)
    {
        // Act & Assert
        MenuKeys.IsItemPage(path).Should().Be(expected);
    }

    [Fact]
    public void EveryKey_IsAnItemOfTheFullMenu()
    {
        // Arrange
        var menu = AppMenu.Build(showDiagnostics: true, apiLogOf: "Telegram");
        var menuKeys = menu.Concat(menu.SelectMany(item => item.Children ?? [])).Select(item => item.Key);
        string[] pageKeys =
        [
            MenuKeys.Home, MenuKeys.GlobalStatistics, MenuKeys.Settings, MenuKeys.Glossary,
            MenuKeys.TelegramApiLog, MenuKeys.WorkflowLog, MenuKeys.CacheManagement,
            ConversationLists.PrivateChats.MenuKey, ConversationLists.Bots.MenuKey,
            ConversationLists.Groups.MenuKey, ConversationLists.Channels.MenuKey,
        ];

        // Assert
        menuKeys.Should().Contain(pageKeys);
    }
}

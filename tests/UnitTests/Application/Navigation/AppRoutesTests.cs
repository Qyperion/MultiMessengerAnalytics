using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class AppRoutesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(DialogKind.Private)]
    [InlineData(DialogKind.Group)]
    public void FinishedRun_OfGroupsOnly_OpensTheGroupsScope_WhereverItWasOpenedFrom(DialogKind? openedFromScope)
    {
        // Act & Assert
        RouteAfter(openedFromScope, ConversationKind.Group, ConversationKind.Group).Should().Be($"{AppRoutes.GlobalStatistics}?scope=groups");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(DialogKind.Private)]
    [InlineData(DialogKind.Group)]
    public void FinishedRun_OfPrivateChatsOnly_OpensThePrivateScope_WhereverItWasOpenedFrom(DialogKind? openedFromScope)
    {
        // Act & Assert
        RouteAfter(openedFromScope, ConversationKind.Private).Should().Be($"{AppRoutes.GlobalStatistics}?scope=private");
    }

    [Theory]
    [InlineData(null, AppRoutes.GlobalStatistics)]
    [InlineData(DialogKind.Private, AppRoutes.GlobalStatistics + "?scope=private")]
    [InlineData(DialogKind.Group, AppRoutes.GlobalStatistics + "?scope=groups")]
    public void FinishedRun_OverBothKinds_OpensTheScopeItWasOpenedFrom(DialogKind? openedFromScope, string expected)
    {
        // Act & Assert
        RouteAfter(openedFromScope, ConversationKind.Private, ConversationKind.Group).Should().Be(expected);
    }

    [Theory]
    [InlineData(null, AppRoutes.GlobalLoading)]
    [InlineData(DialogKind.Private, AppRoutes.GlobalLoading + "?scope=private")]
    [InlineData(DialogKind.Group, AppRoutes.GlobalLoading + "?scope=groups")]
    public void RunPage_OfARun_CarriesTheScopeItWasOpenedFrom(DialogKind? openedFromScope, string expected)
    {
        // Arrange
        var run = new GlobalLoadingProgress([]) { OpenedFromScope = openedFromScope };

        // Act & Assert
        AppRoutes.GlobalLoadingOf(run).Should().Be(expected);
    }

    [Fact]
    public void RunPage_WithoutARun_CarriesNoScope()
    {
        // Act & Assert
        AppRoutes.GlobalLoadingOf(null).Should().Be(AppRoutes.GlobalLoading);
    }

    [Theory]
    [InlineData("/global/loading", null)]
    [InlineData("/global/loading?scope=private", DialogKind.Private)]
    [InlineData("/global/loading?scope=Groups", DialogKind.Group)]
    [InlineData("/global/loading?scope=channels", null)]
    public void GlobalScope_IsReadFromTheAddress_OnlyWhenItNamesOne(string path, DialogKind? expected)
    {
        // Act & Assert
        AppRoutes.GlobalScopeIn("http://localhost:7733" + path).Should().Be(expected);
    }

    [Theory]
    [InlineData(AppRoutes.GlobalPrivateScopeKey, DialogKind.Private)]
    [InlineData(AppRoutes.GlobalGroupScopeKey, DialogKind.Group)]
    [InlineData("channels", null)]
    [InlineData(null, null)]
    public void GlobalScopeOfKey_ReadsTheKeyOfTheScopeSwitch(string? key, DialogKind? expected)
    {
        // Act & Assert
        AppRoutes.GlobalScopeOfKey(key).Should().Be(expected);
    }

    [Fact]
    public void ChatPicker_OpenedFromAScope_LeadsBackToThatScope()
    {
        // Arrange
        var picker = "http://localhost:7733" + AppRoutes.GlobalLoadingFor(DialogKind.Group);

        // Act & Assert
        AppRoutes.WithQueryOf(AppRoutes.GlobalStatistics, picker).Should().Be(AppRoutes.GlobalStatisticsFor(DialogKind.Group));
    }

    [Fact]
    public void AnAccountThatWouldNotOpen_RidesFromTheSignOutToTheLoginPage()
    {
        // Arrange
        var signOut = "http://localhost:7733" + AppRoutes.LogoutAfterNotOpened("47777e08-b10c");

        // Act
        var loginPage = "http://localhost:7733" + AppRoutes.WithQueryOf(AppRoutes.Login, signOut);

        // Assert
        AppRoutes.NotOpenedAccountIn(loginPage).Should().Be("47777e08-b10c");
    }

    [Fact]
    public void ThePlainLoginPage_NamesNoAccountThatWouldNotOpen()
    {
        // Act & Assert
        AppRoutes.NotOpenedAccountIn("http://localhost:7733" + AppRoutes.Login).Should().BeNull();
    }

    [Fact]
    public void AnAccountWhoseConnectionDropped_RidesFromTheSignOutToTheLoginPage_AsNoAccountThatWouldNotOpen()
    {
        // Arrange
        var signOut = "http://localhost:7733" + AppRoutes.LogoutAfterDroppedConnection("47777e08-b10c");

        // Act
        var loginPage = "http://localhost:7733" + AppRoutes.WithQueryOf(AppRoutes.Login, signOut);

        // Assert
        AppRoutes.DroppedConnectionAccountIn(loginPage).Should().Be("47777e08-b10c");
        AppRoutes.NotOpenedAccountIn(loginPage).Should().BeNull();
    }

    [Fact]
    public void EveryFixedAddress_IsTheRouteOfExactlyOnePage()
    {
        // Arrange
        string[] addresses =
        [
            AppRoutes.Home, AppRoutes.Dashboard, AppRoutes.Dialogs, AppRoutes.Bots, AppRoutes.Groups, AppRoutes.Channels,
            AppRoutes.Login, AppRoutes.Logout, AppRoutes.Settings, AppRoutes.Glossary, AppRoutes.GlobalStatistics,
            AppRoutes.GlobalLoading, AppRoutes.About, AppRoutes.TelegramApiLog, AppRoutes.WorkflowLog,
            AppRoutes.CacheManagement, AppRoutes.NotFound,
        ];

        // Act
        var routes = typeof(AppRoutes).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template)
            .ToList();

        // Assert
        addresses.Should().OnlyContain(address => routes.Count(route => route == address) == 1);
    }

    private static string RouteAfter(DialogKind? openedFromScope, params ConversationKind[] kinds) => AppRoutes.GlobalStatisticsAfterRun(
        [.. kinds.Select((kind, index) => new GlobalChatSelection { Kind = kind, Id = $"{index}" })], openedFromScope);
}

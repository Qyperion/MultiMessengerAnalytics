using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class AppMenuTests
{
    private static readonly string[] KeysWithoutDiagnostics =
        ["home", "global-stat", "dialogs", "bots", "groups", "channels", "settings", "glossary"];

    [Fact]
    public void Build_AddsEveryConversationList_BetweenGlobalStatisticsAndSettings()
    {
        // Arrange & Act
        var keys = AppMenu.Build(showDiagnostics: false).Select(item => item.Key);

        // Assert
        keys.Should().Equal(KeysWithoutDiagnostics);
    }

    [Fact]
    public void Build_LeavesOutTheKindsOfConversationTheMessengerDoesNotHave()
    {
        // Act
        var keys = AppMenu.Build(showDiagnostics: false, offers: kind => kind is ConversationKinds.Private or ConversationKinds.Groups)
            .Select(item => item.Key);

        // Assert
        keys.Should().Equal("home", "global-stat", "dialogs", "groups", "settings", "glossary");
    }

    [Fact]
    public void Build_ForADemo_LeavesOutSettingsAndDiagnostics_WhateverTheAccountShows()
    {
        // Act
        var keys = AppMenu.Build(showDiagnostics: true, isDemo: true).Select(item => item.Key);

        // Assert
        keys.Should().Equal("home", "global-stat", "dialogs", "bots", "groups", "channels", "glossary");
    }

    [Fact]
    public void Build_WithDiagnosticsShown_AddsDiagnosticsLast()
    {
        // Arrange & Act
        var keys = AppMenu.Build(showDiagnostics: true).Select(item => item.Key);

        // Assert
        keys.Should().Equal([.. KeysWithoutDiagnostics, "diagnostics"]);
    }

    [Fact]
    public void Build_ForAProviderThatMakesNoApiCalls_LeavesTheApiLogOut()
    {
        // Arrange & Act
        var diagnostics = AppMenu.Build(showDiagnostics: true, apiLogOf: null)
            .Single(item => item.Key == "diagnostics");

        // Assert
        diagnostics.Children.Select(item => item.Key).Should().Equal("diagnostics-workflows", "diagnostics-cache");
    }

    [Fact]
    public void Build_GroupsCachePageUnderDiagnostics()
    {
        // Arrange & Act
        var diagnostics = AppMenu.Build(showDiagnostics: true, apiLogOf: "Telegram")
            .Single(item => item.Key == "diagnostics");

        // Assert
        diagnostics.Children.Select(item => item.Key)
            .Should().Equal("diagnostics-telegram", "diagnostics-workflows", "diagnostics-cache");
    }

    [Theory]
    [InlineData("Telegram", "Telegram API")]
    [InlineData("Signal", "Signal API")]
    public void Build_NamesTheApiLogAfterTheMessengerItCalls(string messenger, string expected)
    {
        // Arrange & Act
        var diagnostics = AppMenu.Build(showDiagnostics: true, apiLogOf: messenger)
            .Single(item => item.Key == "diagnostics");

        // Assert
        diagnostics.Children.Single(item => item.Key == "diagnostics-telegram").Name.Should().Be(expected);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedYearFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;

public partial class WrappedDeckFileTests
{
    public static TheoryData<bool> PrivateAndGroup => [false, true];

    [Theory]
    [MemberData(nameof(PrivateAndGroup))]
    public async Task File_HoldsEverySlideOfTheDeck_InItsOrder(bool isGroup)
    {
        // Arrange
        var data = isGroup ? Group(ownerMessages: 120) : ABusyPrivateYear();

        // Act
        string html = await RenderAsync(data);

        // Assert
        SlideInTemplate().Matches(html).Select(match => match.Groups["kind"].Value)
            .Should().Equal(Kinds(data).Select(kind => kind.ToString().ToLowerInvariant()));
    }

    [Theory]
    [MemberData(nameof(PrivateAndGroup))]
    public async Task File_AsksForNothingOutsideItself_AndLinksOnlyToTheRepository(bool isGroup)
    {
        // Act
        string html = await RenderAsync(isGroup ? Group(ownerMessages: 120) : ABusyPrivateYear());

        // Assert
        OutsideReference().Matches(html).Select(match => match.Value.Trim()).Should().Equal($"href=\"{ExternalSites.GitHub}\"");
    }

    [Fact]
    public async Task File_LeavesOutWhatNeedsTheApp_AndKeepsTheReplay()
    {
        // Act
        string html = await RenderAsync(ABusyPrivateYear());

        // Assert
        html.Should().NotContainAny("wrapped-frame__links\"", "Back to statistics", "wrapped-years\"");
        html.Should().Contain(">Replay</button>");
    }

    [Fact]
    public async Task File_ShowsTheTextOfAMessage_NeverRunsIt()
    {
        // Arrange
        const string hostile = "</template><script>alert(1)</script>";
        var year = ABusyPrivateYear();
        var data = year with { RecipientName = hostile, LongestMessage = year.LongestMessage! with { Preview = hostile } };

        // Act
        string html = await RenderAsync(data, title: hostile);

        // Assert
        html.Should().NotContain("<script>alert").And.Contain("&lt;script&gt;alert(1)");
    }

    [Fact]
    public void SlideStyles_AreThoseOfTheSlidesAlone()
    {
        // Act
        string styles = WrappedDeckFile.SlideStylesOf(WrappedDeckFiles.ScopedStyles);

        // Assert
        styles.Should().Contain(".wrapped-avatars").And.Contain(".wrapped-your-words");
        styles.Should().NotContainAny(".stat-tile", ".about");
    }

    [Fact]
    public void SlideStyles_NotFound_FailTheSave_InsteadOfAFileWithoutThem()
    {
        // Act
        var act = () => WrappedDeckFile.SlideStylesOf(".wrapped-avatars{display:flex}");

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    private static Task<string> RenderAsync(WrappedYearData data, string title = "Bob") =>
        WrappedDeckFiles.Create().RenderAsync(title, data, WrappedSlidePlanner.Plan(data));

    [GeneratedRegex(@"<template><div class=""wrapped-slide wrapped-slide-(?<kind>\w+)""", RegexOptions.None, matchTimeoutMilliseconds: 5000)]
    private static partial Regex SlideInTemplate();

    [GeneratedRegex(@"\s(?:src|href)=""[^""]*""|url\((?!""data:)[^)]*\)|@import[^;]*;|https?://[^\s""'<]+", RegexOptions.None, matchTimeoutMilliseconds: 5000)]
    private static partial Regex OutsideReference();
}

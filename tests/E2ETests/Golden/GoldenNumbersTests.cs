using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Worlds;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;
using static MultiMessengerAnalytics.E2ETests.Golden.FigureCheck;

namespace MultiMessengerAnalytics.E2ETests.Golden;

/// <summary>The figures of the hand-counted world as a person reads them on the pages, against the counts written
/// beside the world. Each source runs the same tests: a figure both sources tell reads the same in both.</summary>
public abstract partial class GoldenNumbersTests(IAppPage app) : E2ETest(app)
{
    private static readonly string Nora = GoldenWorld.Owner.FullName;
    private static readonly string Leo = GoldenWorld.Leo.FullName;
    private static readonly string Ivy = GoldenWorld.Ivy.FullName;

    /// <summary>The source tells the views and forwards of a channel's posts.</summary>
    protected abstract bool TellsPostCounters { get; }

    [E2EFact]
    public async Task PrivateChat_ShowsTheCountedFigures()
    {
        // Arrange
        var check = new FigureCheck();
        const string chat = "Leo";

        // Act
        await BlazorCircuit.OpenAsync(Page, GoldenChats.LeoChat);
        await OpenAsync("Overview");
        await check.KpiAsync(Page, chat, "Messages", Count(GoldenNumbers.LeoChat.Messages));
        await check.CellAsync(Page, chat, "Messages", Nora, Count(GoldenNumbers.LeoChat.ByNora));
        await check.CellAsync(Page, chat, "Messages", Leo, Count(GoldenNumbers.LeoChat.ByLeo));

        await OpenAsync("Highlights");
        await check.KpiAsync(Page, chat, "Biggest day", $"{Count(GoldenNumbers.LeoChat.BiggestDayMessages)} messages", Day(GoldenNumbers.LeoChat.BiggestDay));
        await check.KpiAsync(Page, chat, "Top word", GoldenNumbers.LeoChat.TopWord, $"used {Count(GoldenNumbers.LeoChat.TopWordUses)} times");
        await check.KpiAsync(Page, chat, "Longest message", $"{Count(GoldenNumbers.LeoChat.LongestMessageChars)} chars",
            $"{Nora} · {Day(GoldenNumbers.LeoChat.LongestMessageDay)}");
        await check.KpiAsync(Page, chat, "Longest silence", $"{Count(GoldenNumbers.LeoChat.LongestSilenceDays)} days",
            $"{Day(GoldenNumbers.LeoChat.LongestSilenceFirstDay)} – {Day(GoldenNumbers.LeoChat.LongestSilenceLastDay)}");

        await OpenAsync("Time", "Date statistics");
        await check.CellAsync(Page, chat, "Days with messages", "All", Count(GoldenNumbers.LeoChat.ActiveDays));

        await OpenAsync("Time", "Day starters / enders");
        await check.CellAsync(Page, chat, Leo, "Days opened", Count(GoldenNumbers.LeoChat.DaysLeoOpened));
        await check.CellAsync(Page, chat, Nora, "Days opened", Count(GoldenNumbers.LeoChat.DaysNoraOpened));
        await check.CellAsync(Page, chat, Leo, "Open %", GoldenNumbers.LeoChat.LeoOpenedShare);
        await check.CellAsync(Page, chat, Leo, "Days closed", Count(GoldenNumbers.LeoChat.DaysLeoClosed));
        await check.CellAsync(Page, chat, Nora, "Days closed", Count(GoldenNumbers.LeoChat.DaysNoraClosed));

        await OpenAsync("Media", "Media statistics");
        await check.CellAsync(Page, chat, "Photos", Nora, Count(GoldenNumbers.LeoChat.Photos));
        await check.CellAsync(Page, chat, "Videos", "All", Count(GoldenNumbers.LeoChat.Videos));
        await check.CellAsync(Page, chat, "Stickers", "All", Count(GoldenNumbers.LeoChat.Stickers));
        await check.CellAsync(Page, chat, "Voice messages", "All", Count(GoldenNumbers.LeoChat.VoiceMessages));
        await check.CellAsync(Page, chat, "Total media files", "All", Count(GoldenNumbers.LeoChat.MediaFiles));

        await OpenAsync("Engagement", "Reactions");
        await check.CellAsync(Page, chat, "Reactions received", "All", Count(GoldenNumbers.LeoChat.Reactions));
        await check.CellAsync(Page, chat, "Reactions received", Nora, Count(GoldenNumbers.LeoChat.ReactionsToNora));

        await OpenAsync("Engagement", "Replies");
        await check.KpiAsync(Page, chat, "Total replies", Count(GoldenNumbers.LeoChat.Replies));

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task Group_RanksItsMembers_CountsItsMemberEvents_AndWhoAnsweredWhomMost()
    {
        // Arrange
        var check = new FigureCheck();
        const string group = "Group";

        // Act
        await BlazorCircuit.OpenAsync(Page, GoldenChats.Group);
        await OpenAsync("Overview");
        await check.KpiAsync(Page, group, "Messages", Count(GoldenNumbers.Group.Messages));
        check.Equal($"{group} › leaderboard, members", [.. GoldenNumbers.Group.Leaderboard.Select(row => row.Member)],
            await Figures.ColumnAsync(Page, "Member", "Member leaderboard"));
        check.Equal($"{group} › leaderboard, messages", [.. GoldenNumbers.Group.Leaderboard.Select(row => Count(row.Messages))],
            await Figures.ColumnAsync(Page, "Messages", "Member leaderboard"));

        await OpenAsync("Members", "Roster");
        check.Equal($"{group} › membership events", GoldenNumbers.Group.MemberEvents,
            Count((await Figures.ColumnAsync(Page, "Event", "Membership timeline")).Count));

        await OpenAsync("Members", "Dynamics");
        await check.KpiAsync(Page, group, "Joins recorded", Count(GoldenNumbers.Group.Joins));
        await check.KpiAsync(Page, group, "Leaves recorded", Count(GoldenNumbers.Group.Leaves));

        await OpenAsync("Engagement", "Replies");
        await check.KpiAsync(Page, group, "Total replies", Count(GoldenNumbers.Group.Replies));

        await OpenAsync("Interactions", "Network");
        await check.CellAsync(Page, group, Leo, Ivy, Count(GoldenNumbers.Group.LeoRepliesToIvy), "Reply matrix — who replies to whom");

        await OpenAsync("Highlights");
        await check.KpiAsync(Page, group, "Pinned message", Day(GoldenNumbers.Group.LatestPinDay),
            $"by {Ivy} · {Count(GoldenNumbers.Group.Pins)} pins in all", $"“{GoldenNumbers.Group.LatestPinned}”");
        check.Equal($"{group} › chat events", ["Chat photo changed"], await Figures.ColumnAsync(Page, "Event", "Chat events"));
        check.Equal($"{group} › chat events, times", [Count(GoldenNumbers.Group.PhotoChanges)], await Figures.ColumnAsync(Page, "Times", "Chat events"));

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task Channel_CountsItsPosts_AndFindsTheMostViewedOneWhereTheSourceTellsViews()
    {
        // Arrange
        var check = new FigureCheck();
        const string channel = "Channel";

        // Act
        await BlazorCircuit.OpenAsync(Page, GoldenChats.Channel);
        await OpenAsync("Overview");
        await check.KpiAsync(Page, channel, "Posts", Count(GoldenNumbers.Channel.Posts));
        if (TellsPostCounters)
            await check.KpiAsync(Page, channel, "Average views", GoldenNumbers.Channel.AverageViews, $"median {GoldenNumbers.Channel.MedianViews}");
        else
            check.Absent($"{channel} › Average views", await Figures.HasKpiAsync(Page, "Average views"));

        await OpenAsync("Highlights");
        if (TellsPostCounters)
            await check.KpiAsync(Page, channel, "Most viewed post", $"{GoldenNumbers.Channel.MostViews} views", quote: $"“{GoldenNumbers.Channel.MostViewedPost}”");
        else
            check.Absent($"{channel} › Most viewed post", await Figures.HasKpiAsync(Page, "Most viewed post"));

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task Global_SumsTheChatsOfAScope_RanksThem_AndComparesTwo()
    {
        // Arrange
        var check = new FigureCheck();
        var run = new PageCheck(App, "golden numbers");
        const string scope = "Global, private chats";

        // Act
        await GlobalRun.OpenAsync(Page, run, "private");
        await OpenAsync("Overview");
        await check.KpiAsync(Page, scope, "Chats analyzed", Count(GoldenNumbers.PrivateScope.Chats));
        await check.KpiAsync(Page, scope, "Total messages", Count(GoldenNumbers.PrivateScope.Messages));
        await check.KpiAsync(Page, scope, "My messages", $"{Count(GoldenNumbers.PrivateScope.ByNora)} · {GoldenNumbers.PrivateScope.NorasShare}");
        await check.KpiAsync(Page, scope, "Active days", Count(GoldenNumbers.PrivateScope.ActiveDays));
        await check.KpiAsync(Page, scope, "Media files", Count(GoldenNumbers.PrivateScope.MediaFiles));
        await check.KpiAsync(Page, scope, "Call time", "12m 34s");

        await OpenAsync("Chats", "Comparison");
        check.Equal($"{scope} › ranking", [Leo, Ivy], await Figures.ColumnAsync(Page, "Chat", "All chats"));
        await check.CellAsync(Page, scope, "Messages", Leo, Count(GoldenNumbers.LeoChat.Messages), "Compare chats");
        await check.CellAsync(Page, scope, "Messages", Ivy, Count(GoldenNumbers.IvyChat.Messages), "Compare chats");
        await check.CellAsync(Page, scope, "Messages", "×", GoldenNumbers.PrivateScope.MessagesRatio, "Compare chats");
        await check.CellAsync(Page, scope, "Active days", Leo, Count(GoldenNumbers.LeoChat.ActiveDays), "Compare chats");
        await check.CellAsync(Page, scope, "Active days", Ivy, Count(GoldenNumbers.IvyChat.ActiveDays), "Compare chats");
        await check.CellAsync(Page, scope, "Active days", "×", GoldenNumbers.PrivateScope.ActiveDaysRatio, "Compare chats");
        await check.CellAsync(Page, scope, "Messages per active day", Leo, GoldenNumbers.PrivateScope.LeoMessagesPerActiveDay, "Compare chats");
        await check.CellAsync(Page, scope, "Messages per active day", Ivy, GoldenNumbers.PrivateScope.IvyMessagesPerActiveDay, "Compare chats");
        await check.CellAsync(Page, scope, "Messages per active day", "×", GoldenNumbers.PrivateScope.MessagesPerActiveDayRatio, "Compare chats");

        await GlobalRun.OpenAsync(Page, run, "groups");
        await OpenAsync("Overview");
        await check.KpiAsync(Page, "Global, groups", "Total messages", Count(GoldenNumbers.Group.Messages));
        await check.KpiAsync(Page, "Global, groups", "Active days", Count(GoldenNumbers.Group.ActiveDays));

        // Assert
        run.AssertClean();
        check.AssertClean();
    }

    [E2EFact]
    public async Task YearWrapped_CountsTheYearsMessagesAndDays_AndNamesItsBusiestMonth()
    {
        // Act
        await BlazorCircuit.OpenAsync(Page, GoldenChats.LeoChat);
        await StatTree.WaitUntilShownAsync(Page);
        await Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "View Year Wrapped" }).ClickAsync();
        var year = Page.Locator(".wrapped-year-chip", new PageLocatorOptions { HasText = "2025" });
        await year.ClickAsync();
        await Expect(year).ToHaveAttributeAsync("aria-current", "page");
        var cover = Page.Locator(".wrapped-slide-cover");
        var shape = Page.Locator(".wrapped-slide-shape");
        var segments = Page.Locator(".wrapped-progress-segment");
        await Expect(cover).ToContainTextAsync(
            $"{Count(GoldenNumbers.LeoChat.MessagesIn2025)} messages · {Count(GoldenNumbers.LeoChat.ActiveDaysIn2025)} days in touch");
        var slides = await segments.CountAsync();
        for (var slide = 1; slide < slides && !await shape.IsVisibleAsync(); slide++)
        {
            await Page.Locator(".wrapped-page").PressAsync("ArrowRight");
            await Expect(segments.Nth(slide)).ToHaveClassAsync(IsCurrent);
        }

        // Assert
        await Expect(shape).ToContainTextAsync("January was the busiest month");
        await Expect(shape).ToContainTextAsync($"{Count(GoldenNumbers.LeoChat.MessagesInJanuary2025)} messages");
    }

    [E2EFact]
    public async Task AYearsSlice_CountsOnlyThatYear()
    {
        // Arrange
        var check = new FigureCheck();
        const string slice = "Leo in 2024";

        // Act
        await BlazorCircuit.OpenAsync(Page, $"{GoldenChats.LeoChat}?period=2024");
        await OpenAsync("Overview");
        await check.KpiAsync(Page, slice, "Messages", Count(GoldenNumbers.LeoChat.MessagesIn2024));
        await OpenAsync("Time", "Date statistics");
        await check.CellAsync(Page, slice, "Days with messages", "All", Count(GoldenNumbers.LeoChat.ActiveDaysIn2024));

        // Assert
        check.AssertClean();
    }

    private static Regex IsCurrent => CurrentSegment();

    private async Task OpenAsync(string top, string? sub = null)
    {
        await StatTree.OpenPathAsync(Page, top, sub);
        await PageCheck.SettleAsync(Page);
    }

    [GeneratedRegex(@"\bis-current\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CurrentSegment();
}

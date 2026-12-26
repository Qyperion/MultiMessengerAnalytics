using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Worlds;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.E2ETests.Golden.FigureCheck;

namespace MultiMessengerAnalytics.E2ETests.Golden;

/// <summary>The settings that decide how the hand-counted world's figures read move them exactly as counted, and once
/// put back, the figures are the first ones again.</summary>
public class GoldenSettingsTests(SessionPage<GoldenSettingsSession> app) : E2ETest(app), IClassFixture<SessionPage<GoldenSettingsSession>>
{
    private const int DefaultDayStart = 4;
    private const string UnitedStates = "English (United States)";
    private const string Ukraine = "Ukrainian (Ukraine)";
    private const string Utc = "(UTC) Coordinated Universal Time";

    private static readonly string Leo = GoldenWorld.Leo.FullName;

    [E2EFact]
    public async Task DaysStartingAtMidnight_GiveTheNightsTheirOwnDates()
    {
        // Arrange
        var check = new FigureCheck();

        // Act
        try
        {
            await SettingsPage.SetDayStartAsync(Page, 0);
            await DaysAsync(check, "days from midnight",
                GoldenNumbers.LeoChatFromMidnight.ActiveDays, GoldenNumbers.LeoChatFromMidnight.BiggestDayMessages, GoldenNumbers.LeoChatFromMidnight.BiggestDay);
        }
        finally
        {
            await SettingsPage.SetDayStartAsync(Page, DefaultDayStart);
        }

        await DaysAsync(check, "days from 04:00 again",
            GoldenNumbers.LeoChat.ActiveDays, GoldenNumbers.LeoChat.BiggestDayMessages, GoldenNumbers.LeoChat.BiggestDay);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task TheUtcClock_MovesTheMessagesNearMidnightToOtherDays()
    {
        // Arrange
        var check = new FigureCheck();

        // Act
        try
        {
            await SettingsPage.SetTimeZoneAsync(Page, "Coordinated Universal Time", Utc);
            await DaysAsync(check, "in UTC",
                GoldenNumbers.LeoChatInUtc.ActiveDays, GoldenNumbers.LeoChatInUtc.BiggestDayMessages, GoldenNumbers.LeoChatInUtc.BiggestDay);
        }
        finally
        {
            await SettingsPage.SetTimeZoneAsync(Page, FirstRunChoices.Default.TimeZone);
        }

        await DaysAsync(check, "in Kyiv again",
            GoldenNumbers.LeoChat.ActiveDays, GoldenNumbers.LeoChat.BiggestDayMessages, GoldenNumbers.LeoChat.BiggestDay);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AnotherRegionalFormat_WritesTheSameFiguresItsOwnWay()
    {
        // Arrange
        var check = new FigureCheck();
        var ukraine = CultureInfo.GetCultureInfo("uk-UA");

        // Act
        try
        {
            await SettingsPage.SetRegionalFormatAsync(Page, Ukraine);
            await FormattedAsync(check, "uk-UA",
                $"1{ukraine.NumberFormat.NumberGroupSeparator}000", "17.01.2025", $"63{ukraine.NumberFormat.NumberDecimalSeparator}64%");
        }
        finally
        {
            await SettingsPage.SetRegionalFormatAsync(Page, UnitedStates);
        }

        await FormattedAsync(check, "en-US again", "1,000", "1/17/2025", GoldenNumbers.LeoChat.LeoOpenedShare);

        // Assert
        check.AssertClean();
    }

    private async Task DaysAsync(FigureCheck check, string where, int activeDays, int biggestDayMessages, DateOnly biggestDay)
    {
        await BlazorCircuit.OpenAsync(Page, GoldenChats.LeoChat);
        await OpenAsync("Highlights");
        await check.KpiAsync(Page, where, "Biggest day", $"{Count(biggestDayMessages)} messages", Day(biggestDay));
        await OpenAsync("Time", "Date statistics");
        await check.CellAsync(Page, where, "Days with messages", "All", Count(activeDays));
    }

    /// <summary>The longest message's length, the biggest day's date and Leo's share of the days he opened.</summary>
    private async Task FormattedAsync(FigureCheck check, string where, string thousand, string biggestDay, string openedShare)
    {
        await BlazorCircuit.OpenAsync(Page, GoldenChats.LeoChat);
        await OpenAsync("Highlights");
        await check.KpiAsync(Page, where, "Longest message", $"{thousand} chars");
        await check.KpiAsync(Page, where, "Biggest day", $"{Count(GoldenNumbers.LeoChat.BiggestDayMessages)} messages", biggestDay);
        await OpenAsync("Time", "Day starters / enders");
        await check.CellAsync(Page, where, Leo, "Open %", openedShare);
    }

    private async Task OpenAsync(string top, string? sub = null)
    {
        await StatTree.OpenPathAsync(Page, top, sub);
        await PageCheck.SettleAsync(Page);
    }
}

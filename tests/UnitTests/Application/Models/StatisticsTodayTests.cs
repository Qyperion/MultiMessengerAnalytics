using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class StatisticsTodayTests
{
    private static readonly DateTime ExportEnd = new(2023, 2, 9, 18, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void AnImportedExport_StandsOnTheDayItsDataEnds()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };
        appState.Services.DataEndsAtUtc = ExportEnd;

        // Act & Assert
        appState.StatisticsToday.Should().Be(new DateOnly(2023, 2, 9));
    }

    [Fact]
    public void ALiveSession_StandsOnTheClocksDay()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.LiveUpdates };
        appState.Services.DataEndsAtUtc = ExportEnd;

        // Act & Assert
        appState.StatisticsToday.Should().BeAfter(new DateOnly(2023, 2, 9));
    }

    [Fact]
    public void AHistoryThatCanBeDownloadedButGetsNothingNewer_StandsOnTheDayItsDataEnds()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.RemoteHistory };
        appState.Services.DataEndsAtUtc = ExportEnd;

        // Act & Assert
        appState.StatisticsToday.Should().Be(new DateOnly(2023, 2, 9));
    }

    [Fact]
    public void AnImportWithoutAKnownEnd_StandsOnTheClocksDay()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.None };

        // Act & Assert
        appState.StatisticsToday.Should().BeAfter(new DateOnly(2023, 2, 9));
    }

    [Theory]
    [InlineData(ProviderCapabilities.None, false)]
    [InlineData(ProviderCapabilities.RemoteHistory, false)]
    [InlineData(ProviderCapabilities.LiveUpdates, true)]
    public void TheHistoryGoesOn_OnlyWhereTheSourceHasSomethingNewerToGive(ProviderCapabilities capabilities, bool goesOn)
    {
        // Act & Assert
        Import(capabilities, chatsEndApart: false).HistoryGoesOn.Should().Be(goesOn);
    }

    [Fact]
    public void OutsideACircuit_TheHistoryGoesOn_AndTodayIsTheClocks()
    {
        // Arrange
        ScopedAppState? none = null;

        // Act & Assert
        none.HistoryGoesOn.Should().BeTrue();
        none.StatisticsToday.Should().Be(none.CalendarToday);
    }

    [Fact]
    public void TheCalendarsDay_IsTheClocks_ForAnImportToo()
    {
        // Act & Assert
        Import(ProviderCapabilities.None, chatsEndApart: false).CalendarToday.Should().BeAfter(new DateOnly(2023, 2, 9));
    }

    private static readonly DateTime ChatEnd = new(2022, 5, 3, 21, 0, 0);

    private static DialogAnalysisResult ChatEndingOn(DateTime lastMessage) => new(
        "c",
        "Chat",
        [TestMessages.Text("1", "u1", lastMessage.AddDays(-30)), TestMessages.Text("2", "u2", lastMessage)],
        TestUsers.AliceBobCara().Where(user => user.Id is "u1" or "u2").ToList(),
        new StatisticsConfiguration(),
        DialogKind.Private);

    private static ScopedAppState Import(ProviderCapabilities capabilities, bool chatsEndApart)
    {
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = capabilities };
        appState.Services.DataEndsAtUtc = ExportEnd;
        appState.Services.ChatsEndApart = chatsEndApart;
        return appState;
    }

    [Fact]
    public void AChatOfASessionWhoseChatsEndApart_StandsOnTheDayOfItsOwnLastMessage()
    {
        // Act & Assert
        Import(ProviderCapabilities.None, chatsEndApart: true).StatisticsTodayOf(ChatEndingOn(ChatEnd)).Should().Be(new DateOnly(2022, 5, 3));
    }

    [Fact]
    public void AChatOfAnExportOfTheWholeAccount_StandsOnTheDayTheSessionsDataEnds()
    {
        // Act & Assert
        Import(ProviderCapabilities.None, chatsEndApart: false).StatisticsTodayOf(ChatEndingOn(ChatEnd)).Should().Be(new DateOnly(2023, 2, 9));
    }

    [Fact]
    public void AChatOfALiveSession_StandsOnTheClocksDay()
    {
        // Act & Assert
        Import(ProviderCapabilities.LiveUpdates, chatsEndApart: true).StatisticsTodayOf(ChatEndingOn(ChatEnd)).Should().BeAfter(new DateOnly(2023, 2, 9));
    }
}

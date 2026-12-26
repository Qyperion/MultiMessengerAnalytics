using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class StatisticsSettingsCardTests
{
    [Fact]
    public void TopPostsHint_NamesOnlyTheRankingsTheProviderCanFill()
    {
        // Act
        var withCounters = Card.Of(ProviderSets.AllData).Hint;
        var withoutCounters = Card.Of(ProviderData.None).Hint;

        // Assert
        withCounters.Should().Contain("most viewed / forwarded / reacted / commented");
        withoutCounters.Should().Be("How many posts the reactions ranking keeps.");
    }

    [Fact]
    public async Task TheResetOfStatisticsSettings_WaitsForAConfirmationThatSaysWhatItChanges()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.StatisticsSettings = StatisticsSettings.Default with { DayStartHour = 6 };
        var card = CardMarkup.Of(appState);

        // Act
        var confirmation = RenderTrees.ParametersOf<Popconfirm>(card.Markup).Should().ContainSingle().Subject;
        var dayStartUntilConfirmed = appState.StatisticsSettings.DayStartHour;
        await ((EventCallback<MouseEventArgs>)confirmation[nameof(Popconfirm.OnConfirm)]).InvokeAsync(new MouseEventArgs());

        // Assert
        ((string)confirmation[nameof(Popconfirm.Title)]).Should().Contain("the day start included");
        dayStartUntilConfirmed.Should().Be(6);
        appState.StatisticsSettings.Should().Be(StatisticsSettings.Default);
    }

    // The card itself, for its markup; its events run without a renderer, which a re-render would need.
    private sealed class CardMarkup : StatisticsSettingsCard, IHandleEvent
    {
        public static CardMarkup Of(ScopedAppState appState)
        {
            var claimsWriter = TestCircuit.ClaimsWriter(appState, new RecordingSessionManager());
            return new CardMarkup
            {
                AppState = appState,
                StatisticsSettingsSaver = new StatisticsSettingsSaver(claimsWriter, appState),
                JsInvoker = new RecordingJsInvoker(),
            };
        }

        public RenderFragment Markup => BuildRenderTree;

        Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem item, object? arg) => item.InvokeAsync(arg);
    }

    private sealed class Card : StatisticsSettingsCardComponent
    {
        public static Card Of(ProviderData? data) => new() { AppState = ProviderAppState.Telling(data ?? ProviderSets.AllData) };

        public string Hint => TopPostsHint;
    }
}

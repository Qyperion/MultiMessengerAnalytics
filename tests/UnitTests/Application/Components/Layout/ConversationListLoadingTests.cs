using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Layout;

public class ConversationListLoadingTests
{
    [Fact]
    public async Task WhileTheListIsOnItsWay_DrawsWhatThePagePutThere()
    {
        // Act
        var html = await RenderAsync(new ScopedAppState());

        // Assert
        html.Should().Contain("placeholder").And.NotContain("Try again");
    }

    [Fact]
    public async Task AfterAFailure_SaysWhy_AndOffersAnotherTry()
    {
        // Act
        var html = await RenderAsync(new ScopedAppState { DashboardFailure = "The connection kept breaking." });

        // Assert
        html.Should().Contain("Your chat list could not be loaded").And.Contain("The connection kept breaking.")
            .And.Contain("Try again").And.NotContain("placeholder");
    }

    [Fact]
    public async Task AfterTheMessengerEndedTheSession_LeadsToSignIn()
    {
        // Act
        var html = await RenderAsync(new ScopedAppState
        {
            DashboardFailure = "Telegram ended this session. Sign in again to go on.",
            Services = { SessionEnded = true },
        });

        // Assert
        html.Should().Contain(SignInAgainButtonComponent.Label).And.NotContain("Try again");
    }

    private static async Task<string> RenderAsync(ScopedAppState appState)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAntDesign();
        services.AddSingleton<IJSRuntime, BrowserlessJsRuntime>();
        services.AddSingleton<IJSInvoker, RecordingJsInvoker>();
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        services.AddSingleton<IWorkflowOrchestrator, RecordingOrchestrator>();
        services.AddSingleton(appState);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(ConversationListLoading.ChildContent)] = (RenderFragment)(builder => builder.AddContent(0, "placeholder")),
        });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<ConversationListLoading>(parameters)).ToHtmlString());
    }
}

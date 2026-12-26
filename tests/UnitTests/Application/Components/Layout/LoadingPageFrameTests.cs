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

public class LoadingPageFrameTests
{
    [Fact]
    public async Task AFailedLoad_SaysWhy_AndOffersAnotherTry()
    {
        // Act
        var html = await RenderAsync(new ScopedAppState());

        // Assert
        html.Should().Contain("The connection kept breaking.").And.Contain("Try again").And.NotContain(SignInAgainButtonComponent.Label);
    }

    [Fact]
    public async Task AFailedLoadOfASessionTheMessengerEnded_LeadsToSignIn()
    {
        // Act
        var html = await RenderAsync(new ScopedAppState { Services = { SessionEnded = true } });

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
        services.AddSingleton(appState);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(LoadingPageFrame.ListTitle)] = "Private chats",
            [nameof(LoadingPageFrame.ListRoute)] = "/dialogs",
            [nameof(LoadingPageFrame.Title)] = "Marta",
            [nameof(LoadingPageFrame.Stage)] = "Loading messages",
            [nameof(LoadingPageFrame.FailureHeading)] = "This chat could not be loaded",
            [nameof(LoadingPageFrame.FailureReason)] = "The connection kept breaking.",
        });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<LoadingPageFrame>(parameters)).ToHtmlString());
    }
}

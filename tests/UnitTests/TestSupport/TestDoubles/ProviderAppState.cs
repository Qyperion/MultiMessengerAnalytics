using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal static class ProviderAppState
{
    /// <summary>A circuit signed in with a provider that can be asked only for <paramref name="capabilities"/>.</summary>
    public static ScopedAppState With(ProviderCapabilities capabilities)
    {
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = capabilities };
        return appState;
    }

    /// <summary>A circuit signed in with a provider whose messages carry only <paramref name="data"/>.</summary>
    public static ScopedAppState Telling(ProviderData data)
    {
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Data = data };
        return appState;
    }
}

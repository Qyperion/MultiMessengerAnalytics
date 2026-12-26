using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using WorkflowCore.Interface;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>A tab of the app without its browser: the Web host's own services over a data folder, and an address opened
/// through the app's router and layouts. Everything a page does until it is drawn runs, its loads included; what waits for
/// the browser (<c>OnAfterRender</c>, scripts, clicks) does not.</summary>
internal sealed class PageRenderHost : IAsyncDisposable
{
    // A page that waits for good would otherwise hang the run instead of failing its test.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    private readonly bool _runsLoads;
    private readonly ServiceProvider _services;
    private readonly AsyncServiceScope _circuit;
    private readonly SignedInUser _user = new();

    private PageRenderHost(string folder, bool isDemo, bool runsLoads)
    {
        _runsLoads = runsLoads;
        _services = DataFolderHost.WebOver(folder, isDemo, services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IJSRuntime, BrowserlessJsRuntime>());
            services.Replace(ServiceDescriptor.Scoped<NavigationManager>(_ => new TestNavigationManager()));
            services.Replace(ServiceDescriptor.Singleton<AuthenticationStateProvider>(_user));
            services.Replace(ServiceDescriptor.Singleton<INavigationInterception, NoInterception>());
            services.AddSingleton<IComponentActivator, UnfinalizedComponents>();
            if (!runsLoads)
                services.Replace(ServiceDescriptor.Singleton<IWorkflowOrchestrator, RecordingOrchestrator>());
        });
        if (runsLoads)
            _services.StartSharedWorkflowHost();
        _circuit = _services.CreateAsyncScope();
    }

    public ScopedAppState AppState => Services.GetRequiredService<ScopedAppState>();

    private IServiceProvider Services => _circuit.ServiceProvider;

    private TestNavigationManager Navigation => (TestNavigationManager)Services.GetRequiredService<NavigationManager>();

    public static PageRenderHost SignedOut(string folder) => new(folder, isDemo: false, runsLoads: true);

    /// <summary>With the one account of the folder signed in.</summary>
    /// <param name="isDemo">As the demo shows the account.</param>
    /// <param name="runsLoads">Off, every load a page starts stays underway for good.</param>
    public static async Task<PageRenderHost> SignedInAsync(string folder, bool isDemo = false, bool runsLoads = true)
    {
        var host = new PageRenderHost(folder, isDemo, runsLoads);
        var sessions = host.Services.GetRequiredService<ISessionManager>();
        await sessions.ActivateSession(sessions.ListSessions().Single().SessionId, TimeZoneInfo.Utc);
        host._user.Principal = host.Services.GetRequiredService<IUserWrapper>().User!;
        return host;
    }

    /// <summary>Opens the address and waits until nothing on the page is still loading by itself.</summary>
    public async Task<OpenedPage> OpenAsync(string address)
    {
        Navigation.Open(address);
        await using var renderer = new TabRenderer(Services, Services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = renderer.BeginRenderingComponent(typeof(CascadingAuthenticationState), ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(CascadingAuthenticationState.ChildContent)] = (RenderFragment)(builder =>
                {
                    builder.OpenComponent<Routes>(0);
                    builder.CloseComponent();
                }),
            }));
            await root.QuiescenceTask.WaitAsync(Patience);
            return new OpenedPage(root.ToHtmlString(), Navigation.Visits.Count == 0 ? null : Navigation.LastUri);
        });
    }

    /// <summary>Waits for a load that goes on after its page was drawn.</summary>
    public static async Task WaitUntilAsync(Func<bool> isLoaded, string what)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!isLoaded())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Waited in vain for {what}.");
            await Task.Delay(PollInterval);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_runsLoads)
            _services.GetRequiredService<IWorkflowHost>().Stop();
        await _circuit.DisposeAsync();
        await _services.DisposeAsync();
    }

    /// <summary>Renders as a live circuit does: the pages load nothing for a prerender.</summary>
    private sealed class TabRenderer(IServiceProvider services, ILoggerFactory loggerFactory) : StaticHtmlRenderer(services, loggerFactory)
    {
        protected override RendererInfo RendererInfo { get; } = new("Server", isInteractive: true);
    }

    private sealed class SignedInUser : AuthenticationStateProvider
    {
        public ClaimsPrincipal Principal { get; set; } = new(new ClaimsIdentity());

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(Principal));
    }

    private sealed class NoInterception : INavigationInterception
    {
        public Task EnableNavigationInterceptionAsync() => Task.CompletedTask;
    }

    /// <summary>A page that throws leaves AntDesign's Tabs half-built, and its finalizer then ends the whole run in place of
    /// the one test.</summary>
    private sealed class UnfinalizedComponents : IComponentActivator
    {
        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            GC.SuppressFinalize(component);
            return component;
        }
    }
}

/// <param name="RedirectedTo">Where the page sent its visitor while it opened, or null.</param>
internal sealed record OpenedPage(string Markup, string? RedirectedTo);

using ApexCharts;

using BlazorECharts.Runtime;
using BlazorECharts.WordCloud;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>Renders statistics tabs the way their page does, with the circuit's services and no browser: the render runs
/// every component's markup and initialization, never a script.</summary>
internal sealed class TabRenderHost : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly HtmlRenderer _renderer;
    private HtmlRootComponent? _root;

    /// <param name="isDemo">Renders as the demo does, whose pages offer less.</param>
    public TabRenderHost(ScopedAppState appState, bool isDemo = false)
    {
        var cache = new FakeCacheService();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAntDesign();
        services.AddApexCharts();
        services.AddECharts().AddWordCloud();
        services.AddSingleton(new DemoMode(isDemo));
        services.AddSingleton(appState);
        services.AddSingleton(appState.Notifier);
        services.AddSingleton(appState.Residency);
        services.AddSingleton(appState.Services);
        services.AddSingleton<IJSRuntime, BrowserlessJsRuntime>();
        services.AddSingleton<IJSInvoker, JSInvoker>();
        services.AddSingleton<NavigationManager>(new TestNavigationManager());
        services.AddSingleton<IWorkflowOrchestrator, RecordingOrchestrator>();
        services.AddSingleton<IGlobalSummaryStore>(new GlobalSummaryStore(() => cache));
        services.AddSingleton<IGlobalChatSelectionStore>(new GlobalChatSelectionStore(() => cache));
        services.AddSingleton<ISessionManager, RecordingSessionManager>();
        services.AddSingleton<IJwtService, FakeJwtService>();
        services.AddSingleton<IAuthTokenStore, RecordingAuthTokenStore>();
        services.AddSingleton<SignInToken>();
        services.AddSingleton<UserClaimsWriter>();
        services.AddSingleton<StatisticsSettingsSaver>();
        services.AddSingleton<StickerArt>();
        services.AddSingleton<MediaPreviews>();
        services.AddSingleton<PairSliceService>();
        services.AddSingleton<PeriodSliceService>();
        services.AddSingleton<IWrappedBuilder, WrappedBuilder>();
        _services = services.BuildServiceProvider();
        _renderer = new HtmlRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
    }

    /// <summary>What the Global tabs read beside the result they are given.</summary>
    public IGlobalSummaryStore Summaries => _services.GetRequiredService<IGlobalSummaryStore>();

    /// <summary>The tab's markup once every component has initialized, inside the values the page cascades to it.</summary>
    public Task<string> RenderAsync(Type tab, IReadOnlyDictionary<string, object> parameters, IReadOnlyList<Cascade> cascades) =>
        _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var content = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(FragmentRoot.ChildContent)] = Wrapped(tab, parameters, cascades),
            });
            _root = await _renderer.RenderComponentAsync<FragmentRoot>(content);
            return _root.Value.ToHtmlString();
        });

    /// <summary>Runs what a component does on its circuit's own thread, such as a choice made in a tab.</summary>
    public Task InvokeAsync(Action action) => _renderer.Dispatcher.InvokeAsync(action);

    /// <summary>The markup of the last rendered tab as it stands now, after what a test made it do.</summary>
    public Task<string> MarkupAsync() => _renderer.Dispatcher.InvokeAsync(() => _root?.ToHtmlString() ?? string.Empty);

    private static RenderFragment Wrapped(Type tab, IReadOnlyDictionary<string, object> parameters, IReadOnlyList<Cascade> cascades) =>
        cascades.Count == 0
            ? builder =>
            {
                builder.OpenComponent<DynamicComponent>(0);
                builder.AddComponentParameter(1, nameof(DynamicComponent.Type), tab);
                builder.AddComponentParameter(2, nameof(DynamicComponent.Parameters), parameters);
                builder.CloseComponent();
            }
    : builder => cascades[0].Open(builder, Wrapped(tab, parameters, [.. cascades.Skip(1)]));

    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
        await _services.DisposeAsync();
    }

    private sealed class FragmentRoot : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
    }
}

/// <summary>A value a statistics page cascades to its tabs under a name.</summary>
internal abstract record Cascade(string Name)
{
    public static Cascade Of<T>(string name, T value) where T : notnull => new Typed<T>(name, value);

    public abstract void Open(RenderTreeBuilder builder, RenderFragment content);

    private sealed record Typed<T>(string Name, T Value) : Cascade(Name) where T : notnull
    {
        public override void Open(RenderTreeBuilder builder, RenderFragment content)
        {
            builder.OpenComponent<CascadingValue<T>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<>.Name), Name);
            builder.AddComponentParameter(2, nameof(CascadingValue<>.Value), Value);
            builder.AddComponentParameter(3, nameof(CascadingValue<>.ChildContent), content);
            builder.CloseComponent();
        }
    }
}

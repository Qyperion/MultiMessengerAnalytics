using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages;

public class AboutComponent : ComponentBase
{
    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [CascadingParameter]
    protected Task<AuthenticationState>? AuthStateTask { get; set; }

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    [Inject]
    protected IDataFolder DataFolder { get; set; } = default!;

    /// <summary>A demo's folder is the server's, which is none of the visitor's business.</summary>
    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;

    protected string MessengerNames => SignInMessenger.NamesOf(ConversationProviderInfos);

    protected bool IsSignedIn { get; private set; }

    protected string BackHref => IsSignedIn ? AppRoutes.Dashboard : AppRoutes.Login;

    protected string BackText => IsSignedIn ? "← Back to the app" : "← Back to sign in";

    protected string[] OpenQuestions { get; private set; } = [];

    protected static string DefaultDayStart => ClockFormat.Hour(StatisticsConstants.Days.DefaultStartHour);

    // The page's prose writes a round number with a no-break space before its thousands.
    private const char NoBreakSpace = '\u00A0';

    private const int ExampleChatThousands = 20;

    private static double DownloadedMessagesPerMinute =>
        TimeSpan.FromMinutes(1) / GlobalDownloadEstimate.TimePerRequest * DialogLoadingWorkflow.MessageChunkSize;

    protected static string DownloadRate => Thousands((int)(DownloadedMessagesPerMinute / 1000));

    protected static string ExampleChatSize => Thousands(ExampleChatThousands);

    protected static string ExampleChatTime => NumberFormat.Quantity(
        (long)Math.Round(DialogLoadingWorkflow.ChunksOf(ExampleChatThousands * 1000) * GlobalDownloadEstimate.TimePerRequest / TimeSpan.FromMinutes(1)),
        "minute");

    private static string Thousands(int thousands) => string.Create(CultureInfo.InvariantCulture, $"{thousands}{NoBreakSpace}000");

    protected override async Task OnInitializedAsync()
    {
        // The prerender never sees the fragment (a browser does not send it); the interactive pass does.
        var fragment = new Uri(Navigation.Uri).Fragment.TrimStart('#');
        OpenQuestions = fragment.Length > 0 ? [fragment] : [];

        var user = AuthStateTask is { } authStateTask ? (await authStateTask).User : null;
        IsSignedIn = SessionManager.IsSignedIn(user);
    }
}

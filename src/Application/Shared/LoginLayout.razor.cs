using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Shared;

public class LoginLayoutComponent : LayoutBasicComponent
{
    private readonly DeferredRedirect _redirectToDashboard = new();

    [CascadingParameter]
    protected HttpContext? HttpContext { get; set; }

    [Inject]
    protected ISessionManager SessionManager { get; set; } = default!;

    [Inject]
    protected IReadOnlyCollection<IConversationProviderInfo> ConversationProviderInfos { get; set; } = default!;

    protected string MessengerNames => SignInMessenger.NamesOf(ConversationProviderInfos);

    protected static IReadOnlyList<LandingFeature> Features { get; } =
    [
        new(Fas.Comments, "Every chat in numbers", "Who writes first, how fast you reply, when you talk, your words and emoji."),
        new(Fas.Users, "Groups and channels", "Who drives the group, who answers whom, reactions, top posts and reach."),
        new(Fas.Globe, "All chats together", "Global statistics across every chat, leagues, records and signals when a chat goes quiet."),
        new(Fas.Gift, "Year Wrapped", "The story of a year with a person or a group, slide by slide."),
    ];

    protected static IReadOnlyList<LandingBadge> Badges { get; } =
    [
        new(Fas.Lock, "Data stays on this computer"),
        new(Fas.Eye, "Read-only access"),
        new(Fas.Code, "Open source"),
        new(Fas.Heart, "Free"),
    ];

    protected override async Task OnInitializedAsync()
    {
        var isAuthenticated = await IsAuthenticated();
        if (!isAuthenticated)
            return;

        // A mid-sign-in JWT would otherwise bounce the user to the dashboard before they enter the code.
        if (SessionManager.IsSignInUnfinished(await GetUser()))
            return;

        _redirectToDashboard.Request(HttpContext, AppRoutes.Dashboard);
    }

    protected override void OnAfterRender(bool firstRender) => _redirectToDashboard.OnAfterFirstRender(Navigation, firstRender);

    protected sealed record LandingFeature(Icon Icon, string Title, string Text);

    protected sealed record LandingBadge(Icon Icon, string Text);
}

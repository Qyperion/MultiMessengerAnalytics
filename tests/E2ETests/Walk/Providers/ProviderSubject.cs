using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Scenario;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

/// <summary>A provider's account for the walks: a few chats written in its format, the way it signs in, and the tabs
/// its source tells nothing for, chat by chat.</summary>
/// <param name="Scope">Names the provider in the walks' scopes.</param>
/// <param name="Messenger">The messenger as the provider names it, the only one its pages may name.</param>
public sealed record ProviderSubject(
    string Scope, string Messenger, World World, Func<World, ExportSignIn> SignInOf, Func<Chat, IReadOnlyList<string>> AbsentTabsOf)
{
    // Every run summarizes the chats with people, and the account holds groups too.
    private static readonly string[] GlobalScopes = ["private", "groups"];

    public ExportSignIn SignIn => SignInOf(World);

    public TheoryData<string> Chats => [.. World.Chats.Select(chat => chat.Name)];

    public Task<PageCheck> WalkAsync(IAppPage app, string chatName)
    {
        var chat = WalkSubjects.ChatOf(World, chatName);
        return ConversationWalk.EveryTabAsync(
            app, $"{Scope}:{chatName}", chat, inDepth: false, Messenger, AbsentTabsOf(chat), page => OpenFromListAsync(page, chat));
    }

    // A source of these keeps no id of the world's: the chat is found by its name in its list, and its statistics are
    // opened by the id the list shows, as a click on the list may land while the list draws itself again.
    private static async Task OpenFromListAsync(IPage page, Chat chat)
    {
        await BlazorCircuit.OpenAsync(page, chat.Kind == ChatKind.Group ? "/groups" : "/dialogs");
        var id = (await ConversationList.Cell(ConversationList.Row(page, chat.Name), "ID").InnerTextAsync()).Trim();
        await BlazorCircuit.OpenAsync(page, $"/dialogs/{id}/statistics");
    }

    /// <summary>A run of Global statistics over the account's chats, then every tab of each scope.</summary>
    public async Task<PageCheck> GlobalAsync(IAppPage app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var check = new PageCheck(app, $"{Scope}:global", Messenger);
        var walk = new TabWalk(app.Page, check);
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.RunAsync(app.Page, check);
                foreach (var scope in GlobalScopes)
                {
                    await BlazorCircuit.OpenAsync(app.Page, $"{GlobalRun.Statistics}?scope={scope}");
                    await StatTree.WaitUntilShownAsync(app.Page);
                    await walk.EveryTabAsync($"Global {scope}", withSwitches: false);
                }
            },
            () => walk.Where);
        return check;
    }
}

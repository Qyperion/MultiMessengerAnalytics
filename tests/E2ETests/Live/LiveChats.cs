using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>The chats of the made-up messenger's accounts, which keep the ids of the world they come from.</summary>
internal static partial class LiveChats
{
    public static Chat Named(string name) => WalkSubjects.ChatOf(SyntheticWorld.Base, name);

    /// <summary>The private chat with the person of this first name.</summary>
    public static Chat WithPartner(string firstName) => SyntheticWorld.Base.Chats.Single(chat =>
        chat.Kind == ChatKind.Private && chat.Members.Any(member => member.FirstName == firstName));

    /// <summary>The count of private chats the list's heading gives: a list shows ten rows a page, and a chat a refresh
    /// brings may stand on another.</summary>
    public static ILocator PrivateChatsCount(IPage page) => page.GetByText(PrivateChatsFact());

    public static async Task<int> PrivateChatsAsync(IPage page)
    {
        var fact = PrivateChatsCount(page);
        await Expect(fact).ToBeVisibleAsync();
        return int.Parse(PrivateChatsFact().Match(await fact.InnerTextAsync()).Groups["count"].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>Matches a figure however the page's culture groups its digits.</summary>
    public static Regex Figure(int value) => new(
        $@"^\s*{string.Join(@"\D?", value.ToString(CultureInfo.InvariantCulture).ToCharArray())}\s*$", RegexOptions.None, TimeSpan.FromSeconds(1));

    public static async Task<int> FigureAsync(ILocator figure) =>
        int.Parse(NotDigits().Replace(await figure.InnerTextAsync(), string.Empty), CultureInfo.InvariantCulture);

    /// <summary>Opens the chat's statistics by their address, in a new page load, and waits for its tabs: a chat not
    /// loaded in the page's circuit is loaded first.</summary>
    public static async Task OpenStatisticsAsync(IPage page, Chat chat)
    {
        await BlazorCircuit.OpenAsync(page, WalkSubjects.StatisticsRoute(chat));
        await StatTree.WaitUntilShownAsync(page);
    }

    [GeneratedRegex(@"^(?<count>\d+) private chats?\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PrivateChatsFact();

    [GeneratedRegex(@"\D", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NotDigits();
}

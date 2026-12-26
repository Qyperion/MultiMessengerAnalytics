using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Application.Shared;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.UnitTests.DemoExport;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages;

/// <summary>Every page the router knows, opened at its address by an account with chats, in each state its visitor may find
/// it: none may throw, draw nothing or show a broken value. A new page joins by itself.</summary>
public sealed partial class PageRenderTests(PreparedSmallWorld account) : IClassFixture<PreparedSmallWorld>
{
    private const string NoSuchChat = "404404";

    private static readonly IReadOnlyList<RoutedPage> Pages =
    [
        .. typeof(MainLayout).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>(), (type, route) => new RoutedPage(type, route.Template))
            // It draws nothing: it signs the account out and leads to the sign-in.
            .Where(page => page.Type != typeof(Logout)),
    ];

    /// <summary>The addresses that show a page another way than its bare route.</summary>
    private static readonly IReadOnlyList<string> OtherAddresses =
    [
        AppRoutes.GlobalStatisticsFor(DialogKind.Group),
        AppRoutes.GlobalLoadingFor(DialogKind.Group),
        AppRoutes.LoginWithAnotherAccount,
        .. Enum.GetValues<GlossaryScope>().Select(AppRoutes.GlossaryFor),
    ];

    private static IEnumerable<string> AddressesOfNoChat => [.. Pages.Where(page => !page.IsOfAChat).Select(page => page.Template), .. OtherAddresses];

    [Fact]
    public async Task EveryPage_Renders_OnceTheChatListsAreLoaded()
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder);
        await LoadListsAsync(tab);
        tab.AppState.Settings = tab.AppState.Settings.With(UserSettings.ShowDiagnostics, true);

        // Act
        var problems = await ProblemsAsync(tab, AddressesOfNoChat);

        // Assert
        AllOf(problems).Should().BeEmpty();
    }

    [Theory]
    [InlineData(ConversationKind.Private)]
    [InlineData(ConversationKind.Group)]
    [InlineData(ConversationKind.Channel)]
    public async Task EveryPageOfAChat_Renders_BeforeItsLoadAndAfter(ConversationKind kind)
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder);
        await LoadListsAsync(tab);
        var chats = kind == ConversationKind.Channel
            ? tab.AppState.Channels.Select(ConversationDescriptor.FromChannel).ToList()
            : tab.AppState.AllConversations.Where(chat => chat.Kind == kind).ToList();
        List<string> problems = [];

        // Act
        foreach (var chat in chats)
        {
            problems.AddRange(await ProblemsAsync(tab, AddressesOf(chat)));
            await LoadAsync(tab, chat);
            problems.AddRange(await ProblemsAsync(tab, AddressesOf(chat)));
            (await tab.OpenAsync(LoadingAddressOf(chat))).RedirectedTo.Should().Be(
                kind == ConversationKind.Channel ? AppRoutes.ChannelStatistics(chat.Id) : AppRoutes.DialogStatistics(chat.Id));

            tab.AppState.Settings = tab.AppState.Settings.With(UserSettings.SimpleView, true);
            problems.AddRange(await ProblemsAsync(tab, AddressesOf(chat)));
            tab.AppState.Settings = tab.AppState.Settings.With(UserSettings.SimpleView, false);
        }

        // Assert
        chats.Should().NotBeEmpty();
        AllOf(problems).Should().BeEmpty();
    }

    [Fact]
    public async Task EveryPage_Renders_WhileTheListsAreStillLoading()
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder, runsLoads: false);

        // Act
        var problems = await ProblemsAsync(tab, [.. AddressesOfNoChat, .. AddressesOfAChat(ConversationKind.Private, NoSuchChat)]);

        // Assert
        tab.AppState.IsConversationListLoaded.Should().BeFalse();
        AllOf(problems).Should().BeEmpty();
    }

    [Fact]
    public async Task EveryPage_Renders_WhenTheListsFailedToLoad()
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder, runsLoads: false);
        await tab.OpenAsync(AppRoutes.Dashboard);
        tab.AppState.User = new DtoUser { Id = "1", FirstName = "Olive" };
        tab.AppState.DashboardFailure = "the connection was lost";

        // Act
        var problems = await ProblemsAsync(tab, AddressesOfNoChat);

        // Assert
        AllOf(problems).Should().BeEmpty();
        (await tab.OpenAsync(AppRoutes.Dialogs)).Markup.Should().Contain("the connection was lost");
        (await tab.OpenAsync(AppRoutes.Dashboard)).Markup.Should().Contain("home-section__count").And.NotContain("ant-skeleton-active");
    }

    [Fact]
    public async Task EveryPageOfAChat_Renders_ForAnAddressOfNoChatOfTheAccount()
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder);
        await LoadListsAsync(tab);

        // Act
        var problems = await ProblemsAsync(
            tab, [.. AddressesOfAChat(ConversationKind.Private, NoSuchChat), .. AddressesOfAChat(ConversationKind.Channel, NoSuchChat)]);

        // Assert
        AllOf(problems).Should().BeEmpty();
    }

    [Fact]
    public async Task EveryPage_Renders_WhileGlobalIsCounted_AndAfterwards()
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder);
        await LoadListsAsync(tab);
        var chats = tab.AppState.AllConversations.ToList();
        var run = new GlobalLoadingProgress(
            [.. chats.Select(chat => new GlobalRunChat { Selection = SelectionOf(chat), Name = chat.DisplayTitle ?? string.Empty, PeopleMessagesCount = 100 })]);
        tab.AppState.GlobalLoading = run;
        List<string> problems = [];

        // Act
        GlobalChatResult[] results = [GlobalChatResult.Summarized, GlobalChatResult.Skipped, GlobalChatResult.Empty, GlobalChatResult.Removed, GlobalChatResult.Failed];
        foreach (var (index, chat) in chats.Index())
        {
            run.BeginChat(index);
            run.EnterStage(GlobalChatStage.DownloadingNew);
            if (index == results.Length)
                problems.AddRange(await ProblemsAsync(tab, AddressesOfNoChat));
            run.CompleteChat(index, GlobalChatOutcome.For(SelectionOf(chat), chat, results[index % results.Length], GlobalChatOutcomeReasons.LoadFailed));
        }

        run.Finish(cancelled: false);
        problems.AddRange(await ProblemsAsync(tab, AddressesOfNoChat));

        // Assert
        AllOf(problems).Should().BeEmpty();
    }

    [Fact]
    public async Task ADemo_RendersEveryPageItShows_AndNoneItHasClosed()
    {
        // Arrange
        await using var tab = await PageRenderHost.SignedInAsync(account.Folder, isDemo: true);
        await LoadListsAsync(tab);
        var isOpen = Pages.ToLookup(page => DemoPages.IsOpen(page.Type));

        // Act
        var problems = await ProblemsAsync(tab, isOpen[true].Where(page => !page.IsOfAChat).Select(page => page.Template));

        // Assert
        AllOf(problems).Should().BeEmpty();
        foreach (var closed in isOpen[false])
            new RenderedTab((await tab.OpenAsync(closed.Template)).Markup).Text.Should().BeNullOrWhiteSpace($"{closed.Template} leads home");
    }

    [Fact]
    public async Task AVisitorNotSignedIn_SeesOnlyThePagesOutsideTheAccount()
    {
        // Arrange
        await using var tab = PageRenderHost.SignedOut(account.Folder);
        var isOutside = Pages.Where(page => !page.IsOfAChat).ToLookup(page => page.Type.IsDefined(typeof(LayoutAttribute)));

        // Act
        var problems = await ProblemsAsync(tab, isOutside[true].Select(page => page.Template));

        // Assert
        AllOf(problems).Should().BeEmpty();
        foreach (var page in isOutside[false])
            new RenderedTab((await tab.OpenAsync(page.Template)).Markup).Text.Should().BeNullOrWhiteSpace($"{page.Template} leads to the sign-in");
    }

    [Fact]
    public async Task TheSignInWithAnotherAccount_LeadsBackToTheSavedOnes()
    {
        // Arrange
        await using var tab = PageRenderHost.SignedOut(account.Folder);

        // Act
        var another = new RenderedTab((await tab.OpenAsync(AppRoutes.LoginWithAnotherAccount)).Markup).Text;
        var plain = new RenderedTab((await tab.OpenAsync(AppRoutes.Login)).Markup).Text;

        // Assert
        another.Should().Contain("← Back").And.NotContain("Continue as");
        plain.Should().Contain("Continue as").And.NotContain("← Back");
    }

    /// <summary>A pass over the addresses, each problem with the address it was met at.</summary>
    private async Task<IReadOnlyList<string>> ProblemsAsync(PageRenderHost tab, IEnumerable<string> addresses)
    {
        List<string> problems = [];
        foreach (var address in addresses)
        {
            try
            {
                var page = await tab.OpenAsync(address);
                // The folder's own path is shown on purpose, and a test's names its project.
                var markup = page.Markup.Replace(account.Folder, "the data folder", StringComparison.OrdinalIgnoreCase);
                problems.AddRange(new RenderedTab(markup).Problems(_ => true).Select(problem => $"{address} {problem}"));
            }
            catch (Exception exception)
            {
                problems.Add($"{address} throws {exception}");
            }
        }

        return problems;
    }

    /// <summary>In one text: a failed check of a list would name the first alone.</summary>
    private static string AllOf(IEnumerable<string> problems) => string.Join(Environment.NewLine, problems);

    private static async Task LoadListsAsync(PageRenderHost tab)
    {
        foreach (var list in new[] { AppRoutes.Dialogs, AppRoutes.Groups, AppRoutes.Channels })
            await tab.OpenAsync(list);
        await PageRenderHost.WaitUntilAsync(() => tab.AppState is { IsConversationListLoaded: true, IsAnyScoutingInProgress: false }, "the chat lists");
    }

    private static async Task LoadAsync(PageRenderHost tab, ConversationDescriptor chat)
    {
        await tab.OpenAsync(LoadingAddressOf(chat));
        await PageRenderHost.WaitUntilAsync(
            () => chat.Kind == ConversationKind.Channel
                ? tab.AppState.Residency.HasChannelStatistics(ResidencyKeys.ForChannel(chat.Id))
                : tab.AppState.Residency.HasStatistics(chat.Id),
            $"the statistics of {chat.DisplayTitle}");
    }

    private static string LoadingAddressOf(ConversationDescriptor chat) =>
        chat.Kind == ConversationKind.Channel ? AppRoutes.ChannelLoading(chat.Id) : AppRoutes.DialogLoading(chat.Id);

    private static GlobalChatSelection SelectionOf(ConversationDescriptor chat) => new() { Kind = chat.Kind, Id = chat.Id };

    private static IEnumerable<string> AddressesOf(ConversationDescriptor chat) => AddressesOfAChat(chat.Kind, chat.Id);

    private static IEnumerable<string> AddressesOfAChat(ConversationKind kind, string id) => Pages
        .Where(page => page.Template.Contains(kind == ConversationKind.Channel ? "{ChannelId}" : "{DialogId}", StringComparison.Ordinal))
        .Select(page => Parameter().Replace(page.Template, parameter => parameter.Groups["name"].Value switch
        {
            "DialogId" or "ChannelId" => id,
            "Year" => WorldGenerator.EndUtc.Year.ToString(CultureInfo.InvariantCulture),
            var name => throw new InvalidOperationException($"Tell this test what {name} of {page.Template} may be."),
        }));

    [GeneratedRegex(@"\{(?<name>\w+)(:\w+)?\}", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Parameter();

    private sealed record RoutedPage(Type Type, string Template)
    {
        public bool IsOfAChat => Template.Contains('{', StringComparison.Ordinal);
    }
}

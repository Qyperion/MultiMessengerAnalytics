using AntDesign;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class DialogWrappedTests
{
    private const string OwnerId = "1";

    [Fact]
    public void DefaultYear_OpensOnTheLastFinishedYear_NotTheBusiestOne()
    {
        // Arrange
        var statistics = History(
            new DateTime(2018, 3, 1), new DateTime(2018, 4, 1), new DateTime(2018, 5, 1),
            new DateTime(2024, 6, 1),
            new DateTime(2026, 2, 1), new DateTime(2026, 3, 1));

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2026);

        // Assert
        year.Should().Be(2024);
    }

    [Fact]
    public void DefaultYear_AYearOfServiceMessagesAlone_IsNoYearToOpen()
    {
        // Arrange — the contact joined in 2022, the talk began this year.
        var statistics = Analyses.PrivateChat(
            "2", "Bob",
            [
                TestMessages.Service("joined", new DateTime(2022, 3, 1)),
                TestMessages.Text("1", OwnerId, new DateTime(2026, 2, 1)),
            ],
            [new User { Id = OwnerId, FirstName = "Alice" }, new User { Id = "2", FirstName = "Bob" }]);

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2026);

        // Assert
        year.Should().Be(2026);
    }

    [Fact]
    public void DefaultYear_HistoryOfOnlyTheCurrentYear_OpensOnIt()
    {
        // Arrange
        var statistics = History(new DateTime(2026, 2, 1), new DateTime(2026, 9, 1));

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2026);

        // Assert
        year.Should().Be(2026);
    }

    [Fact]
    public void DefaultYear_ChatThatEndedYearsAgo_OpensOnItsLastYear()
    {
        // Arrange
        var statistics = History(new DateTime(2019, 2, 1), new DateTime(2021, 9, 1));

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2026);

        // Assert
        year.Should().Be(2021);
    }

    [Fact]
    public void DefaultYear_NewYearsNightBeforeTheDayBoundary_BelongsToTheYearBefore()
    {
        // Arrange
        var statistics = History(new DateTime(2025, 6, 1), new DateTime(2026, 1, 1, 2, 0, 0));

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2027);

        // Assert
        year.Should().Be(2025);
    }

    [Fact]
    public void DefaultYear_Group_OpensOnTheLastFinishedYearTheOwnerWroteIn()
    {
        // Arrange
        var statistics = GroupHistory(
            ("1", new DateTime(2019, 3, 1)), ("2", new DateTime(2019, 4, 1)),
            ("2", new DateTime(2022, 6, 1)), ("3", new DateTime(2022, 7, 1)),
            ("1", new DateTime(2026, 2, 1)));

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2026);

        // Assert
        year.Should().Be(2019);
    }

    [Fact]
    public void DefaultYear_GroupTheOwnerNeverWroteInAFinishedYear_OpensOnTheLastFinishedYear()
    {
        // Arrange
        var statistics = GroupHistory(
            ("2", new DateTime(2021, 3, 1)), ("3", new DateTime(2022, 6, 1)), ("1", new DateTime(2026, 2, 1)));

        // Act
        int year = YearPicker.DefaultYear(statistics, OwnerId, currentYear: 2026);

        // Assert
        year.Should().Be(2022);
    }

    [Fact]
    public void DefaultYear_PrivateChat_KeepsTheLastFinishedYear_EvenWithoutTheOwnersMessages()
    {
        // Arrange
        var statistics = History(new DateTime(2019, 2, 1), new DateTime(2021, 9, 1));

        // Act
        int year = YearPicker.DefaultYear(statistics, ownerUserId: "2", currentYear: 2026);

        // Assert
        year.Should().Be(2021);
    }

    [Fact]
    public void ProgressSections_RunOverTheSlidesOfOneSection_TheCoverOnItsOwn()
    {
        // Arrange
        var slides = Slides(
            null, WrappedSection.YourYear, WrappedSection.YourYear, WrappedSection.YouTwo, WrappedSection.Finale,
            WrappedSection.Finale);

        // Act
        var sections = YearPicker.Sections(slides);

        // Assert
        sections.Should().Equal(
            (null, 0, 1), ("Your year", 1, 2), ("You two", 3, 1), ("Finale", 4, 2));
    }

    [Fact]
    public void ProgressSections_TheSameSectionAgainLater_StartsARunOfItsOwn()
    {
        // Arrange
        var slides = Slides(WrappedSection.TheGroup, WrappedSection.You, WrappedSection.TheGroup);

        // Act
        var sections = YearPicker.Sections(slides);

        // Assert
        sections.Select(section => section.First).Should().Equal(0, 1, 2);
    }

    [Theory]
    [InlineData(WrappedSlideKind.BiggestDay, "/dialogs/p/statistics?tab=highlights&period=2025", "Highlights · 2025")]
    [InlineData(WrappedSlideKind.Shape, "/dialogs/p/statistics?tab=overTime&sub=volumeTrends&period=2025", "Trends · Volume · 2025")]
    [InlineData(WrappedSlideKind.WhoLeads, "/dialogs/p/statistics?tab=conversations&sub=killerReviverStats&period=2025", "Conversations · Killers & revivers · 2025")]
    [InlineData(WrappedSlideKind.Podium, "/dialogs/p/statistics?tab=overview&period=2025", "Overview · 2025")]
    [InlineData(WrappedSlideKind.GroupWord, "/dialogs/p/statistics?tab=text&sub=wordsStats&period=2025", "Text · Words · 2025")]
    [InlineData(WrappedSlideKind.WhoYouTalkedWith, "/dialogs/p/statistics?tab=engagement&sub=replyStats&period=2025", "Engagement · Replies · 2025")]
    public void Details_OpenTheSlidesTab_OnTheDecksYear(WrappedSlideKind kind, string href, string label)
    {
        // Arrange
        var links = LinksOf(History(new DateTime(2025, 3, 1)));

        // Act
        var details = links.DetailsOf(kind);

        // Assert
        details.Should().Be(new WrappedLink(href, label));
    }

    [Theory]
    [InlineData(WrappedSlideKind.Shape, "/dialogs/p/statistics?tab=overTime&sub=volumeTrends&period=2025", "Over time · 2025")]
    [InlineData(WrappedSlideKind.LateNight, "/dialogs/p/statistics?tab=time&sub=dateStats&period=2025", "Time · 2025")]
    [InlineData(WrappedSlideKind.GroupWord, "/dialogs/p/statistics?tab=text&sub=wordsStats&period=2025", "Words · 2025")]
    [InlineData(WrappedSlideKind.BiggestDay, "/dialogs/p/statistics?tab=highlights&period=2025", "Highlights · 2025")]
    [InlineData(WrappedSlideKind.WhoYouTalkedWith, "/dialogs/p/statistics?tab=engagement&sub=replyStats&period=2025", "Engagement · Replies · 2025")]
    public void Details_InTheSimpleView_NameATabOfTheRowAsTheRowDoes_AndAnyOtherByItsPath(WrappedSlideKind kind, string href, string label)
    {
        // Arrange
        var links = LinksOf(History(new DateTime(2025, 3, 1)), simpleView: true);

        // Act
        var details = links.DetailsOf(kind);

        // Assert
        details.Should().Be(new WrappedLink(href, label));
    }

    [Theory]
    [InlineData(WrappedSlideKind.YearVsLast)]
    [InlineData(WrappedSlideKind.WordsOfTheYears)]
    [InlineData(WrappedSlideKind.Milestones)]
    public void Details_OfASlideThatComparesTheYears_OpenItsTabOnAllTime(WrappedSlideKind kind)
    {
        // Arrange
        var links = LinksOf(History(new DateTime(2025, 3, 1)));

        // Act
        var details = links.DetailsOf(kind);

        // Assert
        details.Should().Be(new WrappedLink("/dialogs/p/statistics?tab=overTime&sub=yearOverYear", "Trends · Year over year"));
    }

    [Fact]
    public void Details_LeadToNoTabTheChatDoesNotShow()
    {
        // Arrange
        var links = LinksOf(BotHistory(new DateTime(2025, 3, 1)));

        // Act & Assert
        links.DetailsOf(WrappedSlideKind.WhoLeads).Should().BeNull();
        links.DetailsOf(WrappedSlideKind.Words).Should().NotBeNull();
    }

    [Fact]
    public void WrappedRoute_OfAYearsPeriod_OpensThatYear_AndOfAnyOtherLeavesTheYearToTheDeck()
    {
        // Act & Assert
        DialogStatsComponent.WrappedRouteOf("p", AnalysisPeriod.OfYear(2024)).Should().Be("/dialogs/p/wrapped/2024");
        DialogStatsComponent.WrappedRouteOf("p", AnalysisPeriod.AllTime).Should().Be("/dialogs/p/wrapped");
        DialogStatsComponent.WrappedRouteOf("p", AnalysisPeriod.LastTwelveMonths).Should().Be("/dialogs/p/wrapped");
    }

    [Theory]
    [InlineData(2025, 2024)]
    [InlineData(2018, 2021)]
    public void OtherYear_IsTheYearBefore_OrAfterTheHistorysFirst(int year, int otherYear)
    {
        // Act
        int? other = YearPicker.OtherYear(year, [2026, 2025, 2024, 2021, 2018]);

        // Assert
        other.Should().Be(otherYear);
    }

    [Fact]
    public async Task Dispose_WhileTheYearIsBuilding_LeavesTheClosedDeckWithoutIt()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        appState.Settings = UserSettings.Default;
        appState.Residency.PublishStatistics("dialog", History(new DateTime(2024, 6, 1), new DateTime(2024, 7, 1)));

        var cancellationToken = TestContext.Current.CancellationToken;
        using var builder = new GatedWrappedBuilder(cancellationToken);
        var deck = new Deck(appState, builder, "dialog", 2024);
        var opening = deck.Open();
        try
        {
            await builder.Entered.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        }
        finally
        {
            // The builder may already be waiting when the test times out.
            deck.Dispose();
            builder.Release();
            await opening;
        }

        // Assert
        deck.Data.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9999)]
    public async Task Open_OnAYearNoPeriodCanHold_OpensTheDefaultYear(int year)
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        appState.Settings = UserSettings.Default;
        appState.Residency.PublishStatistics("dialog", History(new DateTime(2024, 6, 1), new DateTime(2024, 7, 1)));
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        builder.Release();
        var deck = new Deck(appState, builder, "dialog", year);

        // Act
        await deck.Open();

        // Assert
        deck.Data!.Year.Should().Be(2024);
    }

    [Theory]
    [InlineData(ProviderCapabilities.None, "2021-08-15")]
    [InlineData(ProviderCapabilities.LiveUpdates, null)]
    public async Task Open_AChatWhoseLastYearIsLongOver_OpensOnIt_AndKnowsWhereAnExportEndsInIt(
        ProviderCapabilities capabilities, string? coveredTo)
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        appState.Settings = UserSettings.Default;
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = capabilities };
        appState.Services.DataEndsAtUtc = new DateTime(2021, 8, 15, 12, 0, 0, DateTimeKind.Utc);
        appState.Residency.PublishStatistics("dialog", History(new DateTime(2020, 6, 1), new DateTime(2021, 8, 1)));
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        builder.Release();
        var deck = new Deck(appState, builder, "dialog", year: null);

        // Act
        await deck.Open();

        // Assert
        deck.Data!.Year.Should().Be(2021);
        deck.Data.IsCurrentYear.Should().BeFalse();
        deck.Data.CoveredTo.Should().Be(coveredTo is null ? null : DateTime.Parse(coveredTo, CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task ChatsLoadedBehindTheDeck_LeaveItsOwn_SoAnotherYearStaysInTheDeck_UntilItCloses()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        appState.Settings = UserSettings.Default;
        appState.Residency.PublishStatistics("dialog", History(new DateTime(2023, 6, 1), new DateTime(2024, 7, 1)));
        appState.Residency.RegisterLoadedDialogAndEvict("dialog", default);
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        builder.Release();
        var deck = new Deck(appState, builder, "dialog", 2024);
        await deck.Open();

        // Act
        Load("b");
        Load("c");
        await deck.Open(2023);
        var (shownYear, address) = (deck.Data?.Year, deck.Address);
        deck.Dispose();
        Load("d");
        Load("e");

        // Assert
        shownYear.Should().Be(2023);
        address.Should().NotContain("loading");
        appState.Residency.HasStatistics("dialog").Should().BeFalse("a closed deck holds nothing");

        void Load(string dialogId)
        {
            appState.Residency.PublishStatistics(dialogId, History(new DateTime(2024, 6, 1)));
            appState.Residency.RegisterLoadedDialogAndEvict(dialogId, default);
        }
    }

    [Fact]
    public void PageStyle_BeforeTheYearIsBuilt_PaintsOwnerAndPartnerInThePaletteColors()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);

        // Act
        var deck = new Deck(appState, builder, "dialog", 2024);

        // Assert
        deck.Style.Should().Be($"--wr-me: {UserColorsPalette.Primary}; --wr-them: {UserColorsPalette.Secondary};");
    }

    [Fact]
    public async Task PageStyle_PrivateDeck_KeepsThePaletteColorsOnceBuilt()
    {
        // Arrange
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        appState.Settings = UserSettings.Default;
        appState.Residency.PublishStatistics("dialog", History(new DateTime(2024, 6, 1), new DateTime(2024, 7, 1)));
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        builder.Release();
        var deck = new Deck(appState, builder, "dialog", 2024);

        // Act
        await deck.Open();

        // Assert
        deck.Data.Should().NotBeNull();
        deck.Style.Should().Be($"--wr-me: {UserColorsPalette.Primary}; --wr-them: {UserColorsPalette.Secondary};");
    }

    [Fact]
    public async Task TurningTheSlide_ClosesTheConversationReadFromIt()
    {
        // Arrange
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        var deck = await OpenedDeck(builder);
        deck.Read(new ConversationTarget("0", "Biggest day"));

        // Act
        deck.Turn();

        // Assert
        deck.Conversation.Should().BeNull();
        deck.SlideIndex.Should().Be(1);
    }

    [Fact]
    public async Task Save_NamesTheFileAfterTheChatAndTheYear()
    {
        // Arrange
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        var deck = await OpenedDeck(builder);

        // Act
        await deck.Save();

        // Assert
        deck.Js.DownloadedFiles.Should().ContainSingle().Which.Should().MatchRegex(@"^dialog_dialog_wrapped_2024_\d{8}_\d{6}\.html$");
        deck.Notifications.Should().ContainSingle().Which.Should().Be(NotificationType.Success);
    }

    [Fact]
    public async Task Save_WhenTheDownloadFails_ReportsTheErrorAndLetsTheSaveRunAgain()
    {
        // Arrange
        using var builder = new GatedWrappedBuilder(TestContext.Current.CancellationToken);
        var deck = await OpenedDeck(builder);
        deck.Js.DownloadFailure = new InvalidOperationException("JS interop failed");

        // Act
        await deck.Save();
        deck.Js.DownloadFailure = null;
        await deck.Save();

        // Assert
        deck.Notifications.Should().Equal(NotificationType.Error, NotificationType.Success);
        deck.Js.DownloadedFiles.Should().ContainSingle();
    }

    private static async Task<Deck> OpenedDeck(GatedWrappedBuilder builder)
    {
        var appState = TestCircuit.SignedIn();
        appState.User = new DtoUser { Id = OwnerId };
        appState.Settings = UserSettings.Default;
        appState.Residency.PublishStatistics("dialog", History(new DateTime(2024, 6, 1), new DateTime(2024, 7, 1)));
        builder.Release();
        var deck = new Deck(appState, builder, "dialog", 2024);
        await deck.Open();
        return deck;
    }

    private static WrappedDeckLinks LinksOf(DialogAnalysisResult history, bool simpleView = false)
    {
        var visibleTabs = DialogStatTabs.VisibleFor(history, ownerUserId: null, showDebug: false);
        var simpleRow = simpleView ? new StatTabRow(visibleTabs, DialogStatTabs.SimpleView) : null;
        return new WrappedDeckLinks("p", visibleTabs, simpleRow, 2025, history.Messages, null, _ => { })
        {
            StatisticsHref = "/dialogs/p/statistics",
        };
    }

    private static List<WrappedSlideData> Slides(params WrappedSection?[] sections)
    {
        var data = WrappedYearData.Empty(2025, "Bob", [2025], new WrappedPerson { UserId = OwnerId, Name = "Alice", IsOwner = true });
        return sections
            .Select(section => new WrappedSlideData { Data = data, Section = section, Eyebrow = "Eyebrow", Headline = "Headline" })
            .ToList();
    }

    private static DialogAnalysisResult History(params DateTime[] dates) => Analyses.PrivateChat(
        "dialog",
        "Dialog",
        dates.Select((date, index) => TestMessages.Text(index.ToString(CultureInfo.InvariantCulture), "1", date, "hi")).ToList(),
        [new User { Id = "1", FirstName = "Alice" }, new User { Id = "2", FirstName = "Bob" }]);

    private static DialogAnalysisResult BotHistory(DateTime date) => Analyses.PrivateChat(
        "bot",
        "Bot",
        new[] { "1", "2" }.Select((fromId, index) => TestMessages.Text(index.ToString(CultureInfo.InvariantCulture), fromId, date.AddMinutes(index), "hi")).ToList(),
        [new User { Id = "1", FirstName = "Alice" }, new User { Id = "2", FirstName = "Bot", IsBot = true }]);

    private static DialogAnalysisResult GroupHistory(params (string FromId, DateTime Date)[] messages) => new(
        "group",
        "Group",
        messages.Select((message, index) => TestMessages.Text(index.ToString(CultureInfo.InvariantCulture), message.FromId, message.Date, "hi")).ToList(),
        [
            new User { Id = "1", FirstName = "Alice" },
            new User { Id = "2", FirstName = "Bob" },
            new User { Id = "3", FirstName = "Carol" },
        ],
        new StatisticsConfiguration(),
        DialogKind.Group);

    private sealed class YearPicker : DialogWrappedComponent
    {
        public static int DefaultYear(DialogAnalysisResult statistics, string ownerUserId, int currentYear) =>
            PickDefaultYear(statistics, ownerUserId, currentYear);

        public static IReadOnlyList<(string? Title, int First, int Count)> Sections(IReadOnlyList<WrappedSlideData> slides) =>
            WrappedProgressSection.Of(slides).Select(section => (section.Title, section.First, section.Count)).ToList();

        public static int? OtherYear(int year, IReadOnlyList<int> availableYears) => OtherYearOf(year, availableYears);
    }

    private sealed class Deck : DialogWrappedComponent
    {
        public Deck(ScopedAppState appState, IWrappedBuilder builder, string dialogId, int? year)
        {
            AppState = appState;
            Builder = builder;
            PeriodSliceService = new PeriodSliceService();
            Navigation = new TestNavigationManager();
            JsInvoker = Js;
            DeckFile = WrappedDeckFiles.Create();
            DialogId = dialogId;
            Year = year;
            OnInitialized();
        }

        public RecordingJsInvoker Js { get; } = new();

        public List<NotificationType> Notifications { get; } = [];

        protected override Task NotifyAsync(string message, NotificationType type = NotificationType.Info, string? description = null, string? key = null)
        {
            Notifications.Add(type);
            return Task.CompletedTask;
        }

        public Task Save() => SaveDeckAsync();

        public ConversationTarget? Conversation => ContextTarget;

        public int SlideIndex => CurrentIndex;

        public void Read(ConversationTarget target) => OpenContext(target);

        public void Turn() => GoToNextSlide();

        public Task Open() => OnParametersSetAsync();

        public Task Open(int year)
        {
            Year = year;
            return OnParametersSetAsync();
        }

        public WrappedYearData? Data => WrappedData;

        public string Style => PageStyle;

        public string Address => Navigation.Uri;
    }

    private sealed class GatedWrappedBuilder(CancellationToken cancellationToken) : IWrappedBuilder, IDisposable
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim _released = new();

        public Task Entered => _entered.Task;

        public void Release() => _released.Set();

        public WrappedYearData Build(
            DialogAnalysisResult history, DialogAnalysisResult? yearSlice, string ownerUserId, string recipientName, int year,
            bool showCommonWords = false)
        {
            _entered.TrySetResult();
            _released.Wait(TimeSpan.FromSeconds(10), cancellationToken);
            return WrappedYearData.Empty(year, recipientName, [year], new WrappedPerson { UserId = ownerUserId, Name = "Alice", IsOwner = true });
        }

        public void Dispose() => _released.Dispose();
    }
}

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Account;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Account;

public class ExportUpdateDialogTests
{
    private static readonly DateTime DataEnds = new(2026, 11, 17, 9, 0, 0, DateTimeKind.Utc);

    private static readonly ConversationChanges Changes = new()
    {
        Updated = [new ChangedConversation(ConversationKind.Private, "2002", "Pat Partner")],
        Removed =
        [
            new ChangedConversation(ConversationKind.Group, "3003", "Team"),
            new ChangedConversation(ConversationKind.Channel, "4004", "Daily News"),
        ],
        Unchanged = 7,
        DataEndsAtUtc = DataEnds,
    };

    private static readonly FileImportReviewAuthProvider Review = new(Changes, new FileImportSummary { PrivateChats = 8 });

    private static readonly DtoUser Owner = new() { Id = "1001", FirstName = "Olive", Phone = "00123456789" };

    [Fact]
    public void ChatLists_NameTheFirstFew_AndCountTheRest()
    {
        // Arrange
        List<ChangedConversation> many = [.. Enumerable.Range(1, 7).Select(index => new ChangedConversation(ConversationKind.Group, $"{index}", $"Chat {index}"))];

        // Act & Assert
        ExportUpdateText.Chats([]).Should().BeNull();
        ExportUpdateText.Chats([many[0]]).Should().Be("1 chat: “Chat 1”");
        ExportUpdateText.Chats(many).Should().Be("7 chats: “Chat 1”, “Chat 2”, “Chat 3”, “Chat 4”, “Chat 5” and 2 more");
    }

    [Fact]
    public void ChatLists_NameTheChatWithOneself_AsTheListsDo()
    {
        // Act & Assert
        ExportUpdateText.Chats([new ChangedConversation(ConversationKind.Private, "1001", "Olive Owner")], ownerUserId: "1001")
            .Should().Be("1 chat: “Saved Messages”");
    }

    [Fact]
    public async Task AFileOverTheImport_IsReviewedBeforeAnythingChanges()
    {
        // Arrange
        var dialog = new TestDialog(_ => Task.FromResult<IAuthProvider?>(Review));

        // Act
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        dialog.Shown.Should().BeSameAs(Review);
        dialog.Facts.Should().BeEquivalentTo(new
        {
            Updated = "1 chat: “Pat Partner”",
            Added = (string?)null,
            Removed = "2 chats: “Team” and “Daily News”",
            Unchanged = "7 chats",
            Rule = ExportUpdateText.AccountRule,
        });
        dialog.TestNavigation.Visits.Should().BeEmpty();
        dialog.Sessions.SavedImports.Should().BeEmpty();
    }

    [Fact]
    public async Task AnArchiveOfAnExportOfSeveral_IsReviewedWithTheArchivesTheChatsComeFrom_AndTheirRule()
    {
        // Arrange
        var review = Review with
        {
            Summary = new FileImportSummary { PrivateChats = 8, Parts = [MessengerExportParts.Export, MessengerExportParts.SecureStorage], JoinedChats = 1 },
        };
        var dialog = new TestDialog(_ => Task.FromResult<IAuthProvider?>(review), new MessengerConversationProviderInfo());

        // Act
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        dialog.ShownParts!.Titles.Should().Equal("Chats before end-to-end encryption", "End-to-end encrypted chats");
        dialog.ShownParts.Note.Should().Be("1 chat is in both archives and is joined into one.");
        dialog.ShownRule.Should().Be(ExportUpdateText.PartRule);
    }

    [Theory]
    [InlineData(TelegramExportConversationProviderInfo.Name)]
    [InlineData(WhatsAppConversationProviderInfo.Name)]
    public async Task FilesOfSingleChats_AreReviewedWithTheRuleTheirProviderGivesTheFileStep(string providerName)
    {
        // Arrange
        IConversationProviderInfo provider = providerName == WhatsAppConversationProviderInfo.Name
            ? new WhatsAppConversationProviderInfo()
            : new TelegramExportConversationProviderInfo();
        var review = Review with { Summary = new FileImportSummary { PrivateChats = 2, IsSingleChat = true } };
        var dialog = new TestDialog(_ => Task.FromResult<IAuthProvider?>(review), provider);

        // Act
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        dialog.ShownRule.Should().NotBeNull().And.Be(provider.ImportGuide?.UpdateRule);
    }

    [Fact]
    public void TheFileStep_IsThatOfTheSessionsProvider()
    {
        // Arrange
        var info = new InstagramConversationProviderInfo();

        // Act
        var dialog = new TestDialog(_ => Task.FromResult<IAuthProvider?>(Review), info);

        // Assert
        dialog.FileGuide.Should().BeSameAs(info.ImportGuide);
    }

    [Fact]
    public async Task AFileTurnedDown_StaysOnTheFileStep_WithTheReason()
    {
        // Arrange
        var dialog = new TestDialog(_ => throw new FileImportRejectedException(FileImportRejection.AnotherAccount, "technical") { AccountName = "Sam" });

        // Act
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        dialog.Shown.Should().BeNull();
        dialog.ShownError.Should().Be("This export is of another account, Sam. To see it, sign in with it as another account.");
    }

    [Fact]
    public async Task AFileThatCannotBeKept_SaysNothingHasChanged()
    {
        // Arrange
        var dialog = new TestDialog(_ => throw new IOException("The rows could not be saved."));

        // Act
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        dialog.Shown.Should().BeNull();
        dialog.ShownError.Should().Be(ExportUpdateText.ReadFailed);
    }

    [Fact]
    public async Task AnApplyThatFails_GoesBackToTheFileStep_AndSaysTheChatsAreAsTheyWere()
    {
        // Arrange
        var dialog = new TestDialog(step => step is FileImportReviewAuthProvider
            ? throw new IOException("The rows could not be saved.")
            : Task.FromResult<IAuthProvider?>(Review));
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Act
        await dialog.Apply();

        // Assert
        dialog.Shown.Should().BeNull();
        dialog.ShownError.Should().Be(ExportUpdateText.ApplyFailed);
        dialog.TestNavigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public async Task Apply_DropsTheSummariesOfRemovedChats_KeepsTheNewDate_AndStartsTheAppAfresh()
    {
        // Arrange
        var dialog = new TestDialog(step => Task.FromResult<IAuthProvider?>(step switch
        {
            FileImportReviewAuthProvider { Apply: true } => new FileImportedAuthProvider(new FileImportSummary()) { Changes = Changes },
            _ => Review,
        }));
        var summaries = new GlobalSummaryStore(() => dialog.Cache);
        await summaries.Upsert(Summaries.Chat("2002"), DateTime.UtcNow, TestContext.Current.CancellationToken);
        await summaries.Upsert(Summaries.Chat("3003", kind: DialogKind.Group), DateTime.UtcNow, TestContext.Current.CancellationToken);
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Act
        await dialog.Apply();

        // Assert
        (await summaries.Get(DialogKind.Group, "3003", TestContext.Current.CancellationToken)).Should().BeNull();
        (await summaries.Get(DialogKind.Private, "2002", TestContext.Current.CancellationToken)).Should().NotBeNull();
        dialog.Sessions.SavedImports.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Key = "session-import", Value = (Owner, (DateTime?)DataEnds) });
        dialog.TestNavigation.Visits.Should().Equal((AppRoutes.Dashboard, true));
    }

    [Fact]
    public async Task AFileThatChangesNoChat_OffersOnlyToClose_WhichDropsIt()
    {
        // Arrange
        var unchanged = new FileImportReviewAuthProvider(new ConversationChanges { Unchanged = 1, DataEndsAtUtc = DataEnds }, new FileImportSummary { PrivateChats = 1 });
        var passed = new List<IAuthProvider?>();
        var dialog = new TestDialog(step =>
        {
            passed.Add(step);
            return Task.FromResult<IAuthProvider?>(step is FileImportReviewAuthProvider ? null : unchanged);
        });
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });
        var offeredOnlyClose = dialog.OffersOnlyClose;

        // Act
        await dialog.Close();

        // Assert
        offeredOnlyClose.Should().BeTrue();
        passed[^1].Should().BeOfType<FileImportReviewAuthProvider>().Which.Apply.Should().BeFalse();
        dialog.Closes.Should().Be(1);
        dialog.TestNavigation.Visits.Should().BeEmpty();
        dialog.Sessions.SavedImports.Should().BeEmpty();
    }

    [Fact]
    public async Task AFileThatChangesAChat_OffersToApply()
    {
        // Arrange
        var dialog = new TestDialog(_ => Task.FromResult<IAuthProvider?>(Review));

        // Act
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Assert
        dialog.OffersOnlyClose.Should().BeFalse();
    }

    [Fact]
    public async Task Cancel_AtTheReview_DropsTheFile_AndChangesNothing()
    {
        // Arrange
        var passed = new List<IAuthProvider?>();
        var dialog = new TestDialog(step =>
        {
            passed.Add(step);
            return Task.FromResult<IAuthProvider?>(step is FileImportReviewAuthProvider ? null : Review);
        });
        await dialog.Read(new FileImportAuthProvider { Content = Stream.Null });

        // Act
        await dialog.Close();

        // Assert
        passed[^1].Should().BeOfType<FileImportReviewAuthProvider>().Which.Apply.Should().BeFalse();
        dialog.Shown.Should().BeNull();
        dialog.Closes.Should().Be(1);
        dialog.TestNavigation.Visits.Should().BeEmpty();
    }

    private sealed class TestDialog : ExportUpdateDialogComponent
    {
        private readonly Host _host = new();

        public TestDialog(Func<IAuthProvider?, Task<IAuthProvider?>> next, IConversationProviderInfo? provider = null)
        {
            provider ??= new TelegramExportConversationProviderInfo();
            Cache = new FakeCacheService();
            AppState = new ScopedAppState
            {
                Services =
                {
                    DataProvider = new FakeDataProvider { NextAuthProviderHandler = next, UserInfoHandler = _ => Task.FromResult(Owner) },
                    CacheService = Cache,
                },
                SessionId = "session-import",
            };
            SessionManager = Sessions;
            Navigation = TestNavigation;
            JsInvoker = new RecordingJsInvoker();
            ProviderName = provider.ProviderName;
            ConversationProviderInfos = [provider];
            OnClose = EventCallback.Factory.Create(_host, _host.Close);
        }

        public FakeCacheService Cache { get; }

        public RecordingSessionManager Sessions { get; } = new();

        public TestNavigationManager TestNavigation { get; } = new();

        public FileImportReviewAuthProvider? Shown => Review;

        public string? ShownError => Error;

        public FileImportGuide? FileGuide => Guide;

        public int Closes => _host.Closes;

        public object Facts => new { Updated, Added, Removed, Unchanged, Rule };

        public FileImportParts? ShownParts => Parts;

        public string? ShownRule => Rule;

        public bool OffersOnlyClose => ChangesNothing;

        public Task Read(IAuthProvider file) => ReadAsync(file);

        public Task Apply() => ApplyAsync();

        public Task Close() => CloseAsync();
    }

    // Stands in for the account menu: a callback whose target is the dialog itself would re-render it, and nothing
    // renders here.
    private sealed class Host
    {
        public int Closes { get; private set; }

        public void Close() => Closes++;
    }
}

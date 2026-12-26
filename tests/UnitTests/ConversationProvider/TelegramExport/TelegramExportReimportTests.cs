using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportReimportTests
{
    private const long GroupId = 3003;

    private static readonly DtoInputPeer Partner = new() { Id = "2002", PeerType = DtoInputPeerType.User };
    private static readonly DtoInputPeer Team = new() { Id = "3003", PeerType = DtoInputPeerType.Chat };

    private static string PartnerChat(int messages) =>
        TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(messages));

    private static string Group(int messages) => TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(messages));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FileImportAuthProvider File(string json) => new() { Content = TelegramExportJson.Stream(json) };

    private static async Task<TelegramExportDataProvider> SignedInAsync(RecordingConversationProviderCache cache, string json, FakeTimeProvider? clock = null)
    {
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(cache, clock));
        var imported = await provider.GetNextAuthProvider(File(json), Cancellation);
        imported.Should().BeOfType<FileImportedAuthProvider>();
        return provider;
    }

    private static Task<int> CountAsync(TelegramExportDataProvider provider, DtoInputPeer peer) => provider.GetMessagesCount(peer, Cancellation);

    [Fact]
    public async Task ChangeZoneAsync_TheExportsTimesCarryTheirZone_SoNoRowChanges()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(5)));
        var rows = cache.Data.ToDictionary(row => row.Key, row => row.Value.ToArray());

        // Act
        var changes = await provider.ChangeZoneAsync(TestTimeZones.Kyiv, Cancellation);

        // Assert
        changes.Updated.Should().BeEmpty();
        cache.Data.Should().BeEquivalentTo(rows);
    }

    [Fact]
    public async Task SignIn_FromAFileThatDoesNotTellItsOwner_AsksWhichAuthorOfItsGroupsIsTheUser()
    {
        // Arrange
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));

        // Act
        var question = await provider.GetNextAuthProvider(File(Group(5)), Cancellation);
        var imported = await provider.GetNextAuthProvider(
            ((FileImportOwnerAuthProvider)question!) with { OwnerUserId = "2002" }, Cancellation);

        // Assert
        question.Should().BeOfType<FileImportOwnerAuthProvider>().Which.Authors.Select(author => author.UserId).Should().Equal("1001", "2002");
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.IsSingleChat.Should().BeTrue();
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { Id = new { Id = "2002" }, FirstName = "Pat", LastName = "Partner" }, options => options.ExcludingMissingMembers());
        (await CountAsync(provider, Team)).Should().Be(5);
    }

    [Fact]
    public async Task SignIn_AsNoneOfTheAuthors_KeepsTheExportWithoutAnOwner_NamedAfterItsOneGroup()
    {
        // Arrange
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var question = (FileImportOwnerAuthProvider)(await provider.GetNextAuthProvider(File(Group(5)), Cancellation))!;

        // Act
        var imported = await provider.GetNextAuthProvider(question with { OwnerUserId = null }, Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>();
        provider.IsAuthorized.Should().BeTrue();
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { Id = new { Id = string.Empty }, FirstName = "Team", LastName = string.Empty }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task SignIn_FromOneChannelsExport_AsksNothing_AndHasNoOwner()
    {
        // Arrange
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));

        // Act
        var imported = await provider.GetNextAuthProvider(
            File(TelegramExportJson.Chat("private_channel", 4004, "Daily News", TelegramExportJson.Post(10, 4004))), Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>();
        (await provider.GetUserInfo(Cancellation)).Id.Id.Should().BeEmpty();
        (await provider.GetUserInfo(Cancellation)).FirstName.Should().Be("Daily News");
    }

    [Fact]
    public async Task SignIn_AnAccountsExportWithoutOwnerHoldingOnlyChannels_IsNamedTheExport()
    {
        // Arrange
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var channels = TelegramExportJson.Chat("private_channel", 4004, "Daily News", TelegramExportJson.Post(10, 4004))
            + "," + TelegramExportJson.Chat("private_channel", 4005, "Weekly", TelegramExportJson.Post(10, 4005));

        // Act
        await provider.GetNextAuthProvider(File(TelegramExportJson.Full(channels, owner: null)), Cancellation);

        // Assert
        (await provider.GetUserInfo(Cancellation)).FirstName.Should().Be(TelegramExportConversationProviderInfo.Name);
    }

    [Fact]
    public async Task ANewFileOverTheCorpus_IsReviewedFirst_AndChangesNothingUntilApplied()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + Group(3)));

        // Act
        var review = await provider.GetNextAuthProvider(File(TelegramExportJson.Full(PartnerChat(5))), Cancellation);
        var countWhileReviewed = await CountAsync(provider, Partner);
        var applied = await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = true }, Cancellation);

        // Assert
        var changes = review.Should().BeOfType<FileImportReviewAuthProvider>().Subject.Changes;
        changes.Updated.Select(chat => chat.Name).Should().Equal("Pat Partner");
        changes.Removed.Select(chat => chat.Name).Should().Equal("Team");
        countWhileReviewed.Should().Be(3);
        applied.Should().BeOfType<FileImportedAuthProvider>().Which.Changes.Should().BeEquivalentTo(changes);
        (await CountAsync(provider, Partner)).Should().Be(5);
        (await CountAsync(provider, Team)).Should().Be(0);
        (await provider.GetUserConversations(Cancellation)).Chats.Should().BeEmpty();
    }

    [Fact]
    public async Task ANewFileOverTheCorpus_DroppedAtItsReview_LeavesTheCorpusAndNoRowsOfItsOwn()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3)));
        var rows = cache.Data.Keys.ToList();
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(TelegramExportJson.Full(PartnerChat(5))), Cancellation))!;

        // Act
        var next = await provider.GetNextAuthProvider(review with { Apply = false }, Cancellation);

        // Assert
        next.Should().BeNull();
        cache.Data.Keys.Should().Equal(rows);
        (await CountAsync(provider, Partner)).Should().Be(3);
    }

    [Fact]
    public async Task ANewFileOverTheCorpus_CanceledWhileRead_LeavesTheCorpusAsItWas()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3)));
        var rows = cache.Data.ToDictionary();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        cache.BeforeDataWrite = _ => cancellation.Cancel();

        // Act — the first batch of pages lands, the cancellation stops the second.
        var act = () => provider.GetNextAuthProvider(
            File(TelegramExportJson.Full(PartnerChat((ExportCorpusWriter.RowsPerBatch + 2) * 100))), cancellation.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        cache.Data.Should().BeEquivalentTo(rows);
        (await CountAsync(provider, Partner)).Should().Be(3);
    }

    [Fact]
    public async Task ANewFileOfAnotherAccount_IsTurnedDown_AndLeavesNoRows()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3)));
        var rows = cache.Data.Keys.ToList();
        const string anotherOwner = """{ "user_id": 7007, "first_name": "Sam", "last_name": "Stranger" }""";

        // Act
        var act = () => provider.GetNextAuthProvider(File(TelegramExportJson.Full(PartnerChat(5), owner: anotherOwner)), Cancellation);

        // Assert
        var rejection = (await act.Should().ThrowAsync<FileImportRejectedException>()).Which;
        rejection.Reason.Should().Be(FileImportRejection.AnotherAccount);
        rejection.AccountName.Should().Be("Sam Stranger");
        cache.Data.Keys.Should().Equal(rows);
    }

    [Fact]
    public async Task OneGroupsExportOverTheCorpus_AsksNothing_AndAddsTheGroup()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3)));

        // Act
        var review = await provider.GetNextAuthProvider(File(Group(4)), Cancellation);
        await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = true }, Cancellation);

        // Assert
        review.Should().BeOfType<FileImportReviewAuthProvider>().Which.Changes.Added.Select(chat => chat.Name).Should().Equal("Team");
        (await CountAsync(provider, Partner)).Should().Be(3);
        (await CountAsync(provider, Team)).Should().Be(4);
        (await provider.GetUserInfo(Cancellation)).Id.Id.Should().Be("1001");
        (await provider.GetChatRoster("3003", Cancellation)).Users.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("Team", -999_999, true)]
    [InlineData("Team", 5, false)]
    [InlineData("Hikers", -999_999, false)]
    public async Task ASupergroupsExportOverTheCorpus_IsSaidToMaybeBeTheGroupKept_OnlyByItsNameAndMessagesFromBeforeItsUpgrade(
        string name, long firstId, bool isSaid)
    {
        // Arrange
        var provider = await SignedInAsync(new RecordingConversationProviderCache(), TelegramExportJson.Full(PartnerChat(3) + "," + Group(1)));
        var supergroup = Supergroup(name, firstId);

        // Act
        var review = (await provider.GetNextAuthProvider(File(supergroup), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var reviewAgain = await provider.GetNextAuthProvider(File(supergroup), Cancellation);

        // Assert
        string[] said = isSaid ? ["Team"] : [];
        review.Summary.GroupsMaybeKeptTwice.Should().Equal(said);
        reviewAgain.Should().BeOfType<FileImportReviewAuthProvider>().Which.Summary.GroupsMaybeKeptTwice.Should().Equal(said);
        (await provider.GetUserConversations(Cancellation)).Chats.Select(chat => (chat.Id, chat.Title, chat.MessagesCount))
            .Should().BeEquivalentTo([("3003", "Team", 1), ("5005", name, (int?)2)], "nothing is joined or removed by a name");
    }

    [Fact]
    public async Task AnAccountsExportOverTheCorpus_SaysNothingOfAnUpgradedGroup_AsTheOneFromBeforeGoes()
    {
        // Arrange
        var provider = await SignedInAsync(new RecordingConversationProviderCache(), TelegramExportJson.Full(PartnerChat(3) + "," + Group(1)));

        // Act
        var review = await provider.GetNextAuthProvider(File(TelegramExportJson.Full(PartnerChat(3) + "," + Supergroup("Team", -999_999))), Cancellation);

        // Assert
        review.Should().BeOfType<FileImportReviewAuthProvider>().Which.Should().BeEquivalentTo(
            new { Changes = new { Removed = new[] { new { Id = "3003" } } }, Summary = new { GroupsMaybeKeptTwice = Array.Empty<string>() } });
    }

    private static string Supergroup(string name, long firstId) => TelegramExportJson.Chat(
        "private_supergroup", 5005, name,
        TelegramExportJson.Message(firstId, TelegramExportJson.PartnerId, "Pat Partner"), TelegramExportJson.Message(8, TelegramExportJson.OwnerId, "Olive Owner"));

    [Fact]
    public async Task JoinAsync_LaysTheJoiningCorpusOverTheEarlierOne_ByTheSameRule()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, TelegramExportJson.Full(PartnerChat(3)));
        var joining = new RecordingConversationProviderCache();
        var signingIn = await FileImports.OpenAsync(new TelegramExportDataProvider(joining));
        var question = (FileImportOwnerAuthProvider)(await signingIn.GetNextAuthProvider(File(Group(4)), Cancellation))!;
        await signingIn.GetNextAuthProvider(question with { OwnerUserId = "1001" }, Cancellation);
        var joiningRows = joining.Data.ToDictionary();

        // Act
        var changes = (await ExportSessionJoin.JoinAsync(joining, earlier, cancellationToken: Cancellation)).Changes;

        // Assert
        changes.Added.Select(chat => chat.Name).Should().Equal("Team");
        var reopened = await FileImports.OpenAsync(new TelegramExportDataProvider(earlier));
        (await CountAsync(reopened, Partner)).Should().Be(3);
        (await CountAsync(reopened, Team)).Should().Be(4);
        (await reopened.GetChatRoster("3003", Cancellation)).Users.Should().HaveCount(2);
        joining.Data.Should().BeEquivalentTo(joiningRows);
        (await reopened.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { UserName = "olive", Phone = "00123456789" }, options => options.ExcludingMissingMembers(),
            "an author picked among a group's carries a display name alone");
    }

    [Fact]
    public async Task JoinAsync_BrokenOff_LeavesTheEarlierCorpusAsItWas()
    {
        // Arrange — the earlier session refuses the batch that carries the joining chat's pages.
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, TelegramExportJson.Full(PartnerChat(3)));
        var rows = earlier.Data.ToDictionary();
        var joining = new RecordingConversationProviderCache();
        await SignedInAsync(joining, TelegramExportJson.Full(PartnerChat(250)));
        earlier.BeforeDataWrite = key =>
        {
            if (!rows.ContainsKey(key))
                earlier.RefusedDataKey = key;
        };

        // Act
        var act = () => ExportSessionJoin.JoinAsync(joining, earlier, cancellationToken: Cancellation);

        // Assert
        await act.Should().ThrowAsync<IOException>();
        earlier.Data.Should().BeEquivalentTo(rows);
        (await CountAsync(await FileImports.OpenAsync(new TelegramExportDataProvider(earlier)), Partner)).Should().Be(3);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task JoinAsync_OfAChatWhosePageCannotBeRead_StopsBeforeTheCommit_AndJoinsItWholeOnceItCan(int page, bool readFails)
    {
        // Arrange — the joining chat of 201 messages takes three pages: the one gone is missing or fails to read.
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, TelegramExportJson.Full(PartnerChat(3)));
        var rows = earlier.Data.ToDictionary();
        var joining = new RecordingConversationProviderCache();
        await SignedInAsync(joining, TelegramExportJson.Full(PartnerChat(201)));
        bool IsGone(string key) => key.EndsWith($":page:private:{TelegramExportJson.PartnerId}:{page}", StringComparison.Ordinal);
        if (readFails)
        {
            joining.BeforeDataRead = key =>
            {
                if (IsGone(key))
                    throw new IOException($"The row '{key}' cannot be read.");
            };
        }
        else
        {
            joining.HidesData = IsGone;
        }

        // Act
        var broken = await Record.ExceptionAsync(() => ExportSessionJoin.JoinAsync(joining, earlier, cancellationToken: Cancellation));
        var rowsAfterTheBrokenJoin = earlier.Data.ToDictionary();
        var earlierTexts = await PartnerTextsAsync(earlier);
        joining.BeforeDataRead = null;
        joining.HidesData = null;
        var joiningTexts = await PartnerTextsAsync(joining);
        await ExportSessionJoin.JoinAsync(joining, earlier, cancellationToken: Cancellation);

        // Assert
        broken.Should().BeOfType<IOException>();
        rowsAfterTheBrokenJoin.Should().BeEquivalentTo(rows);
        earlierTexts.Should().HaveCount(3);
        joiningTexts.Should().HaveCount(201).And.OnlyHaveUniqueItems();
        (await PartnerTextsAsync(earlier)).Should().Equal(joiningTexts);
    }

    [Fact]
    public async Task JoinAsync_WhenTheStoreLeavesAPageOutOfItsListOfKeys_JoinsTheChatWhole()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, TelegramExportJson.Full(PartnerChat(3)));
        var joining = new RecordingConversationProviderCache();
        await SignedInAsync(joining, TelegramExportJson.Full(PartnerChat(201)));
        joining.LeavesOutOfKeys = key => key.EndsWith($":page:private:{TelegramExportJson.PartnerId}:1", StringComparison.Ordinal);

        // Act
        await ExportSessionJoin.JoinAsync(joining, earlier, cancellationToken: Cancellation);

        // Assert
        (await PartnerTextsAsync(earlier)).Should().HaveCount(201).And.Equal(await PartnerTextsAsync(joining));
    }

    /// <summary>Oldest first, paged as the app pages a chat.</summary>
    private static async Task<List<string?>> PartnerTextsAsync(RecordingConversationProviderCache cache)
    {
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(cache));
        var texts = new List<string?>();
        for (var offset = 0; ; offset += ProviderLimits.MessagePageSize)
        {
            var page = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = Partner, Offset = offset }, Cancellation);
            if (page.Count == 0)
                break;

            texts.AddRange(page.Select(message => message.Text));
        }

        texts.Reverse();
        return texts;
    }

    [Fact]
    public async Task OneChatsExportOverTheCorpus_KeepsTheOwnerTheAccountSectionNamed()
    {
        // Arrange — the owner of a chat with one person is told by a display name alone.
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3)));

        // Act
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(PartnerChat(5)), Cancellation))!;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        (await CountAsync(provider, Partner)).Should().Be(5);
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { Id = new { Id = "1001" }, UserName = "olive", Phone = "00123456789" }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task OpenAsync_DropsTheRowsOfAnImportAbandonedLongAgo_AndSparesOneStillBeingRead()
    {
        // Arrange — two files read beside the corpus by two hosts and never applied, one an hour and a half ago.
        var cache = new RecordingConversationProviderCache();
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 12, 0, 0, TimeSpan.Zero));
        var first = await SignedInAsync(cache, TelegramExportJson.Full(PartnerChat(3)), clock);
        var second = await FileImports.OpenAsync(new TelegramExportDataProvider(cache, clock));
        var committed = cache.Data.Keys.ToList();
        await first.GetNextAuthProvider(File(TelegramExportJson.Full(PartnerChat(5))), Cancellation);
        var abandoned = cache.Data.Keys.Except(committed).ToList();
        clock.Advance(TimeSpan.FromMinutes(90));
        await second.GetNextAuthProvider(File(TelegramExportJson.Full(PartnerChat(7))), Cancellation);
        var beingRead = cache.Data.Keys.Except(committed).Except(abandoned).ToList();

        // Act
        await FileImports.OpenAsync(new TelegramExportDataProvider(cache, clock));

        // Assert
        abandoned.Should().ContainSingle();
        beingRead.Should().ContainSingle();
        cache.Data.Keys.Should().NotContain(abandoned).And.Contain(beingRead).And.Contain(committed);
    }
}

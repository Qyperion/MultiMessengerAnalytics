using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class MediaStatisticsTabTests
{
    [Fact]
    public void WithoutAlbumIds_TheAlbumCardsAreLeftOut_AndTheNoteSaysWhy()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var export = new MediaTab(stats, ProviderSets.AllData & ~ProviderData.Albums);
        var live = new MediaTab(stats, ProviderSets.AllData);

        // Assert
        export.ShowsAlbums.Should().BeFalse();
        export.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Albums));
        live.ShowsAlbums.Should().BeTrue();
        live.Note.Should().BeNull();
    }

    [Fact]
    public void MediaByType_ListsLinksLast_BelowTheTotalsThatLeaveThemOut()
    {
        // Arrange
        var tab = new MediaTab(Analyses.Private());

        // Act
        var names = tab.RowNames;

        // Assert
        names.TakeLast(3).Should().Equal("Total media files", "Total media size", MediaTypeLabels.LinksNotCountedAsMedia);
        names.Should().NotContain(MediaTypeLabels.Plural(MediaType.WebLink));
    }

    [Fact]
    public void MediaByType_HasARowForEachTypeOfTheSource_EvenAtZero_AndNoneForAnyOther()
    {
        // Arrange
        var stats = Analyses.Private().WithMediaTypes(MediaType.Photo, MediaType.SharedReel);

        // Act
        var names = new MediaTab(stats).RowNames;

        // Assert
        names.Should().Equal("Photos", "Shared reels", "Total media files", "Total media size", MediaTypeLabels.LinksNotCountedAsMedia);
    }

    [Fact]
    public void MediaByType_OfAMessengerWithoutShares_ShowsNoShareRow()
    {
        // Act
        var names = new MediaTab(Analyses.Private()).RowNames;

        // Assert
        names.Should().NotContain(["Shared reels", "Shared posts", "Stories"]);
        names.Should().Contain("Stickers", "a type the source has stays even when nobody sent one");
    }

    [Fact]
    public void TopFileExtensions_IsShown_OnlyForASourceThatSendsFiles()
    {
        // Arrange
        var withFiles = Analyses.Private();
        var withoutFiles = withFiles.WithMediaTypes(MediaType.Photo, MediaType.SharedReel, MediaType.SharedPost);

        // Act
        var messenger = new MediaTab(withFiles);
        var feed = new MediaTab(withoutFiles);

        // Assert
        messenger.ShowsExtensions.Should().BeTrue();
        feed.ShowsExtensions.Should().BeFalse();
    }

    [Fact]
    public void TopFileExtensions_TakeTheRowWithTheTreeBesideTheTable_UnlessTheDiceShareIt()
    {
        // Arrange
        Message File(string id, string name) => new()
        {
            MessageId = id,
            FromId = "u1",
            Date = new DateTime(2024, 3, 1, 12, 0, 0),
            Media = new Media { Type = MediaType.File, FileName = name },
        };
        Message[] files = [File("1", "a.pdf"), File("2", "b.docx"), File("3", "c.zip")];
        var roll = new Message
        {
            MessageId = "4",
            FromId = "u2",
            Date = new DateTime(2024, 3, 1, 12, 1, 0),
            Media = new Media { Type = MediaType.Dice, DiceEmoji = "🎲", DiceValue = 5 },
        };

        // Act
        var alone = new MediaTab(Analyses.PrivateChat("p", "Private", [.. files], ThreePeople[..2]));
        var besideDice = new MediaTab(Analyses.PrivateChat("p", "Private", [.. files, roll], ThreePeople[..2]));

        // Assert
        (alone.ExtensionsColumnSpan, alone.ExtensionsBesideTheirTree).Should().Be((24, true));
        (besideDice.ExtensionsColumnSpan, besideDice.ExtensionsBesideTheirTree).Should().Be((12, false));
    }

    [Fact]
    public void MediaByMember_HasAColumnForEachTypeOfTheSource()
    {
        // Arrange
        var messengerGroup = Analyses.Group(4);
        var feedGroup = messengerGroup.WithMediaTypes(MediaType.Photo, MediaType.VoiceMsg, MediaType.SharedReel, MediaType.SharedStory);

        // Act
        var messengerColumns = new MediaTab(messengerGroup).BreakdownColumns;
        var feedColumns = new MediaTab(feedGroup).BreakdownColumns;

        // Assert
        messengerColumns.Should().Equal("Media", "Photos", "Videos", "Voice messages", "Files", "Stickers", "Size");
        feedColumns.Should().Equal("Media", "Photos", "Voice messages", "Shared reels", "Stories", "Size");
    }

    [Fact]
    public void MediaByUser_LeavesLinksOut_SoEachMembersBarsAddUpToTheirTotalMediaFiles()
    {
        // Arrange
        var stats = Analyses.Private();
        var tab = new MediaTab(stats);
        stats.UsersStatistics.Should().Contain(user => user.MediaStatistics.LinksCount > 0);

        // Act
        var bars = tab.ComparisonBars;

        // Assert
        bars.Select(bar => bar.MediaType).Should().NotContain(MediaTypeLabels.Plural(MediaType.WebLink));
        foreach (var user in stats.UsersStatistics.Where(user => user.User is { }))
        {
            var name = GroupPresentationContext.ResolveMemberName(user);
            bars.Where(bar => bar.UserName == name).Sum(bar => bar.Count)
                .Should().Be(user.MediaStatistics.TotalMediaCount);
        }
    }

    [Fact]
    public void HostTreemap_ShowsOnlyTheTopFifteenHosts()
    {
        // Arrange: site1.com is linked 20 times, site2.com 19 times… site20.com once.
        var users = new List<User> { new() { Id = "u1", FirstName = "Alice" }, new() { Id = "u2", FirstName = "Bob" } };
        var messages = Enumerable.Range(1, 20)
            .SelectMany(site => Enumerable.Range(0, 21 - site)
                .Select(_ => string.Create(CultureInfo.InvariantCulture, $"see https://site{site}.com/page")))
            .Select((text, index) => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = users[index % 2].Id,
                Date = new DateTime(2024, 1, 1).AddMinutes(index),
                Text = text,
            })
            .ToList();
        var tab = new MediaTab(Analyses.PrivateChat("p", "Private", messages, users));

        // Act
        var tiles = tab.Hosts;

        // Assert
        tiles.Should().HaveCount(StatisticsDisplayConstants.Links.TreemapTopHosts);
        tiles[0].Should().Be(new TreemapTile("site1.com", 20));
        tiles[^1].Should().Be(new TreemapTile("site15.com", 6));
        tiles.Should().OnlyContain(tile => !tile.IsRest);
    }

    [Fact]
    public void LinksByHost_WithoutALink_SaysSoInsteadOfAnEmptyTable()
    {
        // Arrange
        var users = new List<User> { new() { Id = "u1", FirstName = "Alice" }, new() { Id = "u2", FirstName = "Bob" } };
        var message = new Message { MessageId = "1", FromId = "u1", Date = new DateTime(2024, 3, 1, 9, 0, 0), Text = "no address here" };

        // Act
        var withoutLinks = new MediaTab(Analyses.PrivateChat("p", "Private", [message], users));
        var withLinks = new MediaTab(Analyses.Private());

        // Assert
        withoutLinks.ShowsLinks.Should().BeFalse();
        withoutLinks.LinksEmptyText.Should().Be("No links in this chat.");
        withLinks.ShowsLinks.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASourceWithoutFileSizes_LeavesThemOut_AndSaysSoOnce(bool isGroup)
    {
        // Arrange
        var users = new List<User> { new() { Id = "u1", FirstName = "Alice" }, new() { Id = "u2", FirstName = "Bob" }, new() { Id = "u3", FirstName = "Cid" } };
        var message = new Message { MessageId = "1", FromId = "u1", Date = new DateTime(2024, 3, 1, 9, 0, 0), Media = new Media { Type = MediaType.Audio, DurationSeconds = 150 } };
        var stats = new DialogAnalysisResult("c", "Chat", [message], isGroup ? users : users[..2], new StatisticsConfiguration(), isGroup ? DialogKind.Group : DialogKind.Private);

        // Act
        var tab = new MediaTab(stats, ProviderSets.AllData & ~ProviderData.MediaDetails);

        // Assert
        tab.RowNames.Should().NotContain("Total media size");
        tab.BreakdownColumns.Should().NotContain("Size");
        tab.ShowsAudioPlayTime.Should().BeFalse();
        tab.Note.Should().Be(ProviderSets.NoteFor(ProviderData.MediaDetails));
    }

    [Fact]
    public void AudioPlayTimeCard_IsShown_OnlyWithAudioThatPlays()
    {
        // Arrange
        var users = new List<User> { new() { Id = "u1", FirstName = "Alice" }, new() { Id = "u2", FirstName = "Bob" } };
        Message Audio(string id, double seconds) => new()
        {
            MessageId = id,
            FromId = "u1",
            Date = new DateTime(2024, 3, 1, 9, 0, 0),
            Media = new Media { Type = MediaType.Audio, DurationSeconds = seconds },
        };
        Message Photo(string id) => new()
        {
            MessageId = id,
            FromId = "u2",
            Date = new DateTime(2024, 3, 1, 9, 5, 0),
            Media = new Media { Type = MediaType.Photo },
        };

        // Act
        var photosOnly = new MediaTab(Analyses.PrivateChat("p", "Private", [Photo("1")], users));
        var withAudio = new MediaTab(Analyses.PrivateChat("p", "Private", [Photo("1"), Audio("2", 150)], users));

        // Assert
        photosOnly.ShowsAudioPlayTime.Should().BeFalse();
        withAudio.ShowsAudioPlayTime.Should().BeTrue();
        withAudio.AudioPlayTime.Should().Be(DurationFormat.FromSeconds(150));
    }

    private const long Pandas = 100;
    private const long Cats = 200;

    private static readonly List<User> ThreePeople =
        [new() { Id = "u1", FirstName = "Alice" }, new() { Id = "u2", FirstName = "Bob" }, new() { Id = "u3", FirstName = "Cid" }];

    private static List<Message> Stickers(params (string From, long StickerId, long SetId)[] sent) => sent
        .Select((sticker, index) => new Message
        {
            MessageId = index.ToString(CultureInfo.InvariantCulture),
            FromId = sticker.From,
            Date = new DateTime(2024, 3, 1, 9, 0, 0).AddMinutes(index),
            Media = new Media { Type = MediaType.Sticker, StickerAltEmoji = "🙂", StickerId = sticker.StickerId, StickerSetId = sticker.SetId },
        })
        .ToList();

    [Fact]
    public void StickerColumns_PrivateChat_GiveEachPersonTheirPacks_WithTheShareOfTheirOwnStickers()
    {
        // Arrange — Alice: three from Pandas (sticker 1 twice), one from Cats; Bob: two from Cats.
        var messages = Stickers(("u1", 1, Pandas), ("u1", 1, Pandas), ("u1", 2, Pandas), ("u1", 5, Cats), ("u2", 5, Cats), ("u2", 6, Cats));
        var tab = new MediaTab(Analyses.PrivateChat("p", "Private", messages, ThreePeople[..2]));

        // Act
        var columns = tab.Stickers;

        // Assert
        tab.ShowsStickers.Should().BeTrue();
        columns.Select(column => column.Title).Should().Equal("Alice", "Bob");
        columns[0].Packs.Select(pack => (pack.SetId, pack.Count, pack.Cover.StickerId, pack.Meta, pack.BarWidth)).Should().Equal(
            (Pandas, 3, 1L, $"{NumberFormat.Percent(0.75)} of their stickers · 2 different", "100%"),
            (Cats, 1, 5L, $"{NumberFormat.Percent(0.25)} of their stickers · 1 different", "33.3%"));
        columns[0].Stickers.Select(sticker => sticker.StickerId).Should().Equal(1, 2, 5);
        columns[1].Packs.Should().ContainSingle().Which.Meta.Should().Be($"{NumberFormat.Percent(1)} of their stickers · 2 different");
    }

    [Fact]
    public void StickerColumns_Group_GiveTheWholeChatWithWhoSendsEachPackMost_AndTheOwner()
    {
        // Arrange — Bob is the owner; Cid sent no sticker.
        var messages = Stickers(("u1", 1, Pandas), ("u1", 2, Pandas), ("u2", 1, Pandas), ("u2", 5, Cats));
        var stats = new DialogAnalysisResult("g", "Group", messages, ThreePeople, new StatisticsConfiguration(), DialogKind.Group);
        var tab = new MediaTab(stats, ownerId: "u2");

        // Act
        var columns = tab.Stickers;

        // Assert
        columns.Select(column => (column.Title, column.MemberId)).Should().Equal(("Whole chat", null), ("Bob", "u2"));
        columns[0].Packs.Select(pack => pack.Meta).Should().Equal(
            $"{NumberFormat.Percent(0.75)} of the stickers · 2 different · mostly Alice · 2",
            $"{NumberFormat.Percent(0.25)} of the stickers · 1 different · mostly Bob · 1");
        columns[1].Packs.Select(pack => pack.Meta).Should().Equal(
            $"{NumberFormat.Percent(0.5)} of their stickers · 1 different",
            $"{NumberFormat.Percent(0.5)} of their stickers · 1 different");
    }

    [Fact]
    public void StickersNote_NamesWhoseStickersTheGalleryShows()
    {
        // Arrange
        var messages = Stickers(("u1", 1, Pandas), ("u2", 5, Cats));
        var group = new DialogAnalysisResult("g", "Group", messages, TestUsers.AliceBobCara(), new StatisticsConfiguration(), DialogKind.Group);

        // Act & Assert
        new MediaTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob())).StickersIntro
            .Should().Be("The sticker packs each person sends from most and their most sent stickers; a forwarded sticker is not counted.");
        new MediaTab(group, ownerId: "u1").StickersIntro
            .Should().Be("The sticker packs used most and the stickers sent most by the whole chat, and by you; a forwarded sticker is not counted.");
        new MediaTab(group, ownerId: "u3").StickersIntro
            .Should().Be("The sticker packs used most and the stickers sent most by the whole chat; a forwarded sticker is not counted.");
    }

    [Fact]
    public void ASourceThatDoesNotTellWhichStickerAMessageHolds_HasNoStickersCard_AndSaysSoOnce()
    {
        // Arrange
        var messages = Stickers(("u1", 1, Pandas), ("u2", 5, Cats));
        var stats = Analyses.PrivateChat("p", "Private", messages, ThreePeople[..2]);

        // Act
        var tab = new MediaTab(stats, ProviderSets.AllData & ~ProviderData.StickerPacks);

        // Assert
        tab.ShowsStickers.Should().BeFalse();
        tab.Note.Should().Be(ProviderSets.NoteFor(ProviderData.StickerPacks));
    }

    [Fact]
    public void AChatWithoutASticker_HasNoStickersCard()
    {
        // Act
        var tab = new MediaTab(Analyses.Private());

        // Assert
        tab.ShowsStickers.Should().BeFalse();
        tab.Note.Should().BeNull();
    }

    private static Message ThroughBot(string id, string from, string botId, string? botName = null) => new()
    {
        MessageId = id,
        FromId = from,
        Date = new DateTime(2024, 3, 1, 9, 0, 0),
        Text = "sent",
        ViaBotId = botId,
        ViaBotName = botName ?? string.Empty,
    };

    private static Message Command(string id, string from, string command) => new()
    {
        MessageId = id,
        FromId = from,
        Date = new DateTime(2024, 3, 1, 10, 0, 0),
        Text = command,
        Entities = [new TextEntity { Type = TextEntityType.BotCommand, Offset = 0, Length = command.Length }],
    };

    private static readonly Message[] BotsAndCommands =
    [
        ThroughBot("1", "u1", "10", "@gif"), ThroughBot("2", "u1", "10", "@gif"), ThroughBot("3", "u2", "20", "@vote"),
        Command("4", "u2", "/start"), Command("5", "u2", "/start@some_bot"), Command("6", "u1", "/help"),
    ];

    [Fact]
    public void BotsAndCommands_PrivateChat_AreRowsOfTheMediaTable_NamedInTheirHints_WithoutCards()
    {
        // Arrange
        var tab = new MediaTab(Analyses.PrivateChat("p", "Private", BotsAndCommands, ThreePeople[..2]));

        // Act
        var rows = tab.Rows.TakeLast(3).ToList();

        // Assert
        rows.Select(row => row.StatName).Should().Equal(MediaTypeLabels.LinksNotCountedAsMedia, "Sent through a bot", "Bot commands");
        rows[1].ValueFunc(tab.Participant("u1")).Should().Be("2");
        rows[1].ValueFunc(tab.Participant("u2")).Should().Be("1");
        rows[1].Tooltip.Should().Be("Messages written with an inline bot, such as a GIF or a sticker search: @gif 2, @vote 1.");
        rows[2].ValueFunc(tab.Participant("u2")).Should().Be("2");
        rows[2].Tooltip.Should().Be(
            "Bot commands typed in a message, a command addressed to one bot counting as the command itself: /start 2, /help 1.");
        tab.ShowsBots.Should().BeFalse();
    }

    [Fact]
    public void BotsAndCommands_Group_KeepTheirCards_AndAreNotRows()
    {
        // Arrange
        var stats = new DialogAnalysisResult("g", "Group", BotsAndCommands, ThreePeople, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = new MediaTab(stats);

        // Assert
        tab.ShowsBots.Should().BeTrue();
        tab.Bots.Should().Equal(new BotRow("10", "@gif", 2, "Alice · 2"), new BotRow("20", "@vote", 1, "Bob · 1"));
        tab.Commands.Should().Equal(new CommandRow("/start", 2, "Bob · 2"), new CommandRow("/help", 1, "Alice · 1"));
    }

    [Fact]
    public void AHintOfManyBots_NamesTheFirstFive_AndCountsTheRest()
    {
        // Arrange — bot N sent N messages.
        var messages = Enumerable.Range(1, 7)
            .SelectMany(bot => Enumerable.Range(0, bot).Select(index => ThroughBot($"{bot}-{index}", "u1", $"{bot}", $"@bot{bot}")))
            .ToList();
        var tab = new MediaTab(Analyses.PrivateChat("p", "Private", messages, ThreePeople[..2]));

        // Act
        var hint = tab.Rows[^1].Tooltip;

        // Assert
        hint.Should().EndWith(": @bot7 7, @bot6 6, @bot5 5, @bot4 4, @bot3 3 and 2 more.");
    }

    [Fact]
    public void ASourceThatDoesNotTellBotsOrMarkItsText_HasNeitherRowsNorCards_AndSaysSoOnce()
    {
        // Arrange
        var pair = Analyses.PrivateChat("p", "Private", BotsAndCommands, ThreePeople[..2]);
        var group = new DialogAnalysisResult("g", "Group", BotsAndCommands, ThreePeople, new StatisticsConfiguration(), DialogKind.Group);
        var untold = ProviderSets.AllData & ~(ProviderData.InlineBots | ProviderData.TextEntities);

        // Act
        var pairTab = new MediaTab(pair, untold);
        var groupTab = new MediaTab(group, untold);

        // Assert
        pairTab.RowNames.Should().NotContain(["Sent through a bot", "Bot commands"]);
        groupTab.ShowsBots.Should().BeFalse();
        pairTab.Note.Should().Be(ProviderSets.NoteFor(ProviderData.InlineBots));
    }

    private static Message Asked(string id, string from, int day, int? totalVoters, bool multiple, params (string Text, int? Voters, bool Chosen)[] options) => new()
    {
        MessageId = id,
        FromId = from,
        Date = new DateTime(2024, 3, day, 12, 0, 0),
        Media = new Media
        {
            Type = MediaType.Poll,
            Poll = new Poll
            {
                Question = $"Question {id}",
                IsMultipleChoice = multiple,
                TotalVoters = totalVoters,
                Options = [.. options.Select(option => new PollOption { Text = option.Text, Voters = option.Voters, IsChosen = option.Chosen })],
            },
        },
    };

    private static DialogAnalysisResult GroupWithQuizzes(int count) => new(
        "g", "Group",
        [
            .. Enumerable.Range(1, count).Select(day => new Message
            {
                MessageId = $"{day}",
                FromId = "u1",
                Date = new DateTime(2024, 3, day, 12, 0, 0),
                Media = new Media { Type = MediaType.Poll, Poll = new Poll { Question = "Which lake?", IsQuiz = true } },
            }),
        ],
        ThreePeople, new StatisticsConfiguration(), DialogKind.Group);

    private static DialogAnalysisResult GroupWithPolls() => new(
        "g", "Group",
        [
            Asked("1", "u1", day: 1, totalVoters: 3, multiple: false, ("Yes", 2, true), ("No", 1, false)),
            Asked("2", "u2", day: 2, totalVoters: 2, multiple: true, ("A", 2, false), ("B", 1, false)),
            Asked("3", "u1", day: 3, totalVoters: null, multiple: false, ("Yes", null, false)),
            new Message { MessageId = "4", FromId = "u3", Date = new DateTime(2024, 3, 4, 12, 0, 0), Text = "ok" },
        ],
        ThreePeople, new StatisticsConfiguration(), DialogKind.Group);

    [Fact]
    public void PollsCard_ShowsEachPollAsABlock_NewestFirst_WithWhoAskedAndHowManyVoted()
    {
        // Arrange
        var tab = new MediaTab(GroupWithPolls());

        // Act
        var blocks = tab.Polls;

        // Assert
        tab.ShowsPolls.Should().BeTrue();
        blocks.Select(block => block.MessageId).Should().Equal("3", "2", "1");
        blocks.Select(block => block.Meta).Should().Equal(
            $"{DateFormat.Day(new DateOnly(2024, 3, 3))} · Alice · no results",
            $"{DateFormat.Day(new DateOnly(2024, 3, 2))} · Bob · 2 voted ({NumberFormat.Percent(2.0 / 3)}) · multiple answers",
            $"{DateFormat.Day(new DateOnly(2024, 3, 1))} · Alice · 3 voted ({NumberFormat.Percent(1)})");
        blocks.Should().OnlyContain(block => block.Target != null, "every poll opens in the conversation panel");
        blocks[2].Poll.Question.Should().Be("Question 1");
    }

    [Fact]
    public void PollsCard_SumsThePollsUp_WithAgreementCountedInVoters()
    {
        // Arrange
        var tab = new MediaTab(GroupWithPolls(), ownerId: "u1");

        // Assert
        tab.PollAuthors.Should().Be("Asked by: Alice 2 · Bob 1");
        tab.PollKinds.Should().Be("1 multiple answers");
        new MediaTab(GroupWithQuizzes(1)).PollKinds.Should().Be("1 quiz");
        new MediaTab(GroupWithQuizzes(2)).PollKinds.Should().Be("2 quizzes");
        tab.Turnout.Should().Be(NumberFormat.Percent((1 + 2.0 / 3) / 2));
        tab.Agreement.Should().Be(NumberFormat.Percent((2.0 / 3 + 1) / 2));
        tab.OwnerVoted.Should().Be("1 of 3");
        tab.PollsIntro.Should().Be(
            "Polls asked here, with their votes as loaded. Turnout counts the voters against the 3 people who wrote in this chat.");
    }

    [Fact]
    public void ASourceThatDoesNotTellWhatAPollAsked_HasNoPollsCard_AndSaysSoOnce()
    {
        // Act
        var tab = new MediaTab(GroupWithPolls(), ProviderSets.AllData & ~ProviderData.Polls);
        var withoutPolls = new MediaTab(Analyses.Group(3));

        // Assert
        tab.ShowsPolls.Should().BeFalse();
        tab.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Polls));
        withoutPolls.ShowsPolls.Should().BeFalse();
    }

    private sealed class MediaTab : MediaStatisticsTabComponent
    {
        public MediaTab(DialogAnalysisResult stats, ProviderData? data = null, string? ownerId = null)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            if (ownerId is not null)
                AppState.User = new MultiMessengerAnalytics.ConversationProvider.Models.Conversations.DtoUser { Id = ownerId };
            if (data is not { } provided)
                return;

            Statistics = stats.ToldOnly(provided);
            AppState = ProviderAppState.Telling(provided);
        }

        public bool ShowsStickers => HasStickers;

        public bool ShowsBots => ShowsBotCards;

        public bool ShowsPolls => HasPolls;

        public IReadOnlyList<PollBlock> Polls => PollBlocks;

        public string PollAuthors => PollAuthorsLine;

        public string PollKinds => PollKindsCaption;

        public string StickersIntro => StickersNote;

        public string Turnout => AverageTurnoutText;

        public string Agreement => AverageAgreementText;

        public string OwnerVoted => OwnerVotedText;

        public string PollsIntro => PollsNote;

        public IReadOnlyList<BotRow> Bots => BotRows;

        public IReadOnlyList<CommandRow> Commands => CommandRows;

        public IReadOnlyList<TableStatItem> Rows => TableStats;

        public UserMessagesStatistics Participant(string id) => Statistics.UsersStatistics.Single(user => user.User?.Id == id);

        public IReadOnlyList<StickerColumn> Stickers => StickerColumns;

        public bool ShowsAlbums => TellsAlbums;

        public string? Note => LeftOutNote;

        public IReadOnlyList<string> RowNames => [.. TableStats.Select(row => row.StatName)];

        public IReadOnlyList<string> BreakdownColumns => MediaBreakdown.ColumnTitles;

        public IReadOnlyList<MediaComparisonViewModel> ComparisonBars => MediaComparisonViewModels;

        public bool ShowsAudioPlayTime => HasAudioPlayTime;

        public string AudioPlayTime => AudioPlayTimeText;

        public IReadOnlyList<TreemapTile> Hosts => HostTiles;

        public bool ShowsExtensions => ShowsFileExtensions;

        public int ExtensionsColumnSpan => ExtensionsSpan;

        public bool ExtensionsBesideTheirTree => ExtensionsSideBySide;

        public bool ShowsLinks => HasLinks;

        public string LinksEmptyText => NoLinksText;
    }
}

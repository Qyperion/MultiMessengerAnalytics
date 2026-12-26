using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class MessageContextAttachmentTests
{
    private static readonly Dictionary<string, string> None = [];

    private static Message Sticker(long? stickerId) => new()
    {
        MessageId = "41",
        FromId = "u1",
        Date = new DateTime(2024, 3, 1, 9, 0, 0),
        Media = new Media { Type = MediaType.Sticker, StickerAltEmoji = "🙂", StickerId = stickerId },
    };

    private static ConversationSource Chat(SourceData known = SourceData.All, bool named = true) =>
        new([], None, None, OwnerId: null, IsGroup: true, WithinPeriod: false)
        {
            KnownData = known,
            Conversation = named ? (ConversationKind.Group, "g1") : null,
        };

    [Fact]
    public void ASourceOfAnAnalysis_NamesItsConversation()
    {
        // Arrange
        var group = Analyses.Group(3);
        var channel = new ChannelAnalysisResult(
            "chan1", "Dev News", [Post("1", new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc), text: "first")], new StatisticsConfiguration());

        // Act
        var ofGroup = ConversationSource.Of(group, None, ownerId: null, withinPeriod: false, None);
        var ofChannel = ConversationSource.Of(channel);

        // Assert
        ofGroup.Conversation.Should().Be((ConversationKind.Group, group.TargetDialogId));
        ofChannel.Conversation.Should().Be((ConversationKind.Channel, "chan1"));
    }

    [Fact]
    public void AStickerWhoseIdTheSourceTells_IsDrawnFromItsOwnMessage()
    {
        // Act
        var sticker = Probe.Of(Chat()).Sticker(Sticker(900));

        // Assert
        sticker.Should().Be((900L, new MessagePlace(ConversationKind.Group, "g1", "41")));
    }

    [Fact]
    public void AStickerKnownOnlyByItsEmoji_KeepsItsWord()
    {
        // Act & Assert
        Probe.Of(Chat()).Sticker(Sticker(stickerId: null)).Should().BeNull();
        Probe.Of(Chat(known: (ProviderSets.AllData & ~ProviderData.StickerPacks).ToDomain())).Sticker(Sticker(900)).Should().BeNull();
        Probe.Of(Chat(named: false)).Sticker(Sticker(900)).Should().BeNull();
    }

    private static Message Asked(Poll poll) => new()
    {
        MessageId = "42",
        FromId = "u1",
        Date = new DateTime(2024, 3, 1, 9, 0, 0),
        Media = new Media { Type = MediaType.Poll, Poll = poll },
    };

    [Fact]
    public void APoll_IsShownWithItsQuestionAndVotes_OnlyWhereTheSourceTellsThem()
    {
        // Arrange
        var poll = new Poll { Question = "Tonight?", TotalVoters = 3, Options = [new PollOption { Text = "Yes", Voters = 3 }] };

        // Act & Assert
        Probe.Of(Chat()).Poll(Asked(poll)).Should().BeSameAs(poll);
        Probe.Of(Chat(known: (ProviderSets.AllData & ~ProviderData.Polls).ToDomain())).Poll(Asked(poll)).Should().BeNull();
        Probe.Of(Chat()).Poll(Sticker(900)).Should().BeNull();
    }

    [Fact]
    public void APollsCaption_NamesItsKinds_AndItsVotersWhereTheResultsCame()
    {
        // Arrange
        var plain = new Poll { Question = "Tonight?", TotalVoters = 1250 };

        // Act & Assert
        Probe.Caption(plain).Should().Be("Poll");
        Probe.Caption(plain with { IsMultipleChoice = true, IsClosed = true }).Should().Be("Poll · multiple answers · closed");
        Probe.Voters(plain).Should().Be($"{NumberFormat.Integer(1250)} voted");
        Probe.Voters(plain with { TotalVoters = null }).Should().BeNull();
    }

    [Fact]
    public void AMessageDeletedForEveryone_IsALineOfWhoDeletedItAndWhen()
    {
        // Arrange
        var source = new ConversationSource([], new Dictionary<string, string> { ["u1"] = "Ann" }, None, OwnerId: null, IsGroup: true, WithinPeriod: false);
        var date = new DateTime(2024, 3, 1, 9, 30, 0);
        static Message Unsent(DateTime date, string? actor) =>
            new() { MessageId = "7", Date = date, ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.MessageUnsent, ActorUserId = actor } };

        // Act
        var probe = Probe.Of(source);

        // Assert
        probe.ServiceLine(Unsent(date, "u1")).Should().Be($"Ann deleted a message for everyone · {DateFormat.Time(date)}");
        probe.ServiceLine(Unsent(date, null)).Should().Be($"Someone deleted a message for everyone · {DateFormat.Time(date)}");
    }

    [Fact]
    public void InAGroup_TheFirstMessageOfARun_CarriesItsAuthorsCircle_AndInAPrivateChatNone()
    {
        // Arrange
        var message = Sticker(stickerId: null);
        var opening = new ConversationItem(message, IsTarget: false, NewDay: null, Pause: null, SenderChanged: true);
        var following = opening with { SenderChanged = false };
        var group = Probe.Of(Chat());
        var privateChat = Probe.Of(new ConversationSource([], None, None, OwnerId: "u2", IsGroup: false, WithinPeriod: false));

        // Act & Assert
        group.Marks(opening).Should().BeTrue();
        group.Marks(following).Should().BeFalse();
        privateChat.Marks(opening).Should().BeFalse();
    }

    [Theory]
    [InlineData("олена", "О")]
    [InlineData("🌸 Anna", "A")]
    [InlineData("+380 50 123", null)]
    [InlineData("🌸🌸", null)]
    [InlineData("u1", null)]
    public void AnAuthorsCircle_HoldsTheFirstLetterOfTheName_AndTheGlyphForANameWithout(string name, string? initial)
    {
        // Arrange — a member the provider knows by no name is named after its id.
        var probe = Probe.Of(new ConversationSource([], new Dictionary<string, string> { ["u1"] = name }, None, OwnerId: null, IsGroup: true, WithinPeriod: false));

        // Act & Assert
        probe.Initial("u1").Should().Be(initial);
    }

    [Fact]
    public void ReactionsOfAPost_AreCountedWithAThousandsSeparator()
    {
        // Arrange
        var post = Post("1", new DateTime(2024, 1, 1), text: "first");
        post.Reactions = [new Reaction { Emoji = "👍", Count = 1234 }];

        // Act & Assert
        Probe.Reactions(post).Should().Equal($"👍 {NumberFormat.Integer(1234)}");
    }

    private sealed class Probe : MessageContextComponent
    {
        public static IEnumerable<string> Reactions(Message message) => ReactionsOf(message);

        public static Probe Of(ConversationSource source) => new() { Source = source };

        public string? ServiceLine(Message message) => ServiceLineOf(message);

        public (long Id, MessagePlace Place)? Sticker(Message message) => StickerOf(message);

        public Poll? Poll(Message message) => PollOf(message);

        public static string Caption(Poll poll) => PollCaptionOf(poll);

        public static string? Voters(Poll poll) => PollVotersOf(poll);

        public bool Marks(ConversationItem item) => ShowsAuthorMark(item);

        public string? Initial(string userId) => AuthorInitialOf(userId);
    }
}

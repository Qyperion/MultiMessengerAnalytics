using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class ChatParticipantsMappingTests
{
    private static readonly DateTime JoinDate = new(2026, 3, 10, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ToDtoParticipants_MapsCreatorAdminAndMember_WithRankInviterAndDate()
    {
        // Arrange
        var fullChat = new ChatFull
        {
            id = 9,
            participants = new ChatParticipants
            {
                chat_id = 9,
                participants =
                [
                    new ChatParticipantCreator { user_id = 1 },
                    new ChatParticipantAdmin { user_id = 2, inviter_id = 1, date = JoinDate },
                    new ChatParticipant { user_id = 3, inviter_id = 2, date = JoinDate.AddDays(1) },
                ],
            },
        };

        // Act
        var participants = fullChat.ToDtoParticipants();

        // Assert
        participants.Should().HaveCount(3);
        participants[0].Should().BeEquivalentTo(
            new DtoChatParticipant { UserId = "1", Rank = DtoChatParticipantRank.Creator });
        participants[1].Should().BeEquivalentTo(
            new DtoChatParticipant { UserId = "2", InviterUserId = "1", JoinedDate = JoinDate, Rank = DtoChatParticipantRank.Admin });
        participants[2].Should().BeEquivalentTo(
            new DtoChatParticipant { UserId = "3", InviterUserId = "2", JoinedDate = JoinDate.AddDays(1), Rank = DtoChatParticipantRank.Member });
    }

    [Fact]
    public void ToDtoParticipants_ZeroInviterAndDefaultDate_BecomeNulls()
    {
        // Arrange & Act
        var fullChat = new ChatFull
        {
            id = 9,
            participants = new ChatParticipants
            {
                chat_id = 9,
                participants = [new ChatParticipant { user_id = 5, inviter_id = 0, date = default }],
            },
        };

        // Assert
        var participant = fullChat.ToDtoParticipants().Should().ContainSingle().Subject;

        participant.UserId.Should().Be("5");
        participant.InviterUserId.Should().BeNull();
        participant.JoinedDate.Should().BeNull();
        participant.Rank.Should().Be(DtoChatParticipantRank.Member);
    }

    [Fact]
    public void ToDtoParticipants_RefusedParticipantList_YieldsEmpty()
    {
        // Arrange & Act
        var fullChat = new ChatFull
        {
            id = 9,
            participants = new ChatParticipantsForbidden { chat_id = 9 },
        };

        // Assert
        fullChat.ToDtoParticipants().Should().BeEmpty();
    }

    [Fact]
    public void ToDtoParticipants_Supergroup_MapsRanksAndJoinDates_ButNoInviters_AndLeavesOutThoseWhoAreGone()
    {
        // Arrange
        var members = new Channels_ChannelParticipants
        {
            participants =
            [
                new ChannelParticipantCreator { user_id = 1 },
                new ChannelParticipantAdmin { user_id = 2, inviter_id = 1, promoted_by = 1, date = JoinDate },
                new ChannelParticipantSelf { user_id = 3, inviter_id = 2, date = JoinDate.AddDays(1) },
                new ChannelParticipant { user_id = 4, date = JoinDate.AddDays(2) },
                new ChannelParticipantLeft { peer = new PeerUser { user_id = 5 } },
                Restricted(6, ChatBannedRights.Flags.send_messages, ChannelParticipantBanned.Flags.left),
                Restricted(7, ChatBannedRights.Flags.view_messages),
                Restricted(8, ChatBannedRights.Flags.send_messages),
            ],
        };

        // Act
        var participants = members.ToDtoParticipants();

        // Assert
        participants.Should().BeEquivalentTo(
        [
            new DtoChatParticipant { UserId = "1", Rank = DtoChatParticipantRank.Creator },
            new DtoChatParticipant { UserId = "2", JoinedDate = JoinDate, Rank = DtoChatParticipantRank.Admin },
            new DtoChatParticipant { UserId = "3", JoinedDate = JoinDate.AddDays(1), Rank = DtoChatParticipantRank.Member },
            new DtoChatParticipant { UserId = "4", JoinedDate = JoinDate.AddDays(2), Rank = DtoChatParticipantRank.Member },
            new DtoChatParticipant { UserId = "8", JoinedDate = JoinDate, Rank = DtoChatParticipantRank.Member },
        ], options => options.WithStrictOrdering());

        static ChannelParticipantBanned Restricted(long userId, ChatBannedRights.Flags rights, ChannelParticipantBanned.Flags flags = default) => new()
        {
            flags = flags,
            peer = new PeerUser { user_id = userId },
            date = JoinDate,
            banned_rights = new ChatBannedRights { flags = rights },
        };
    }

    [Fact]
    public void ToDtoParticipants_NullOrNonGroupFullChat_YieldsEmpty()
    {
        // Act & Assert
        ((ChatFullBase)null!).ToDtoParticipants().Should().BeEmpty();
        new ChannelFull { id = 9 }.ToDtoParticipants().Should().BeEmpty();
        new ChatFull { id = 9, participants = null }.ToDtoParticipants().Should().BeEmpty();
    }
}

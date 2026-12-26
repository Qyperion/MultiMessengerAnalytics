using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportMessagesTests
{
    private static readonly DateTime Date = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Message_IsSomeonesWithItsReactorsKnown_AndWhatNoImportTellsEmpty()
    {
        var message = ExportMessages.Message("10", "7", Date, "hi", new DtoMedia(), new DtoCall(), [new DtoReaction { Emoji = "👍", Count = 1 }]);

        message.Should().BeEquivalentTo(
            new { MessageId = "10", FromId = "7", Date, Text = "hi", ReactorsFetched = true, ViaBotId = "", GroupedId = "", PostAuthor = "" },
            options => options.ExcludingMissingMembers());
        message.Reactions.Should().ContainSingle().Which.Emoji.Should().Be("👍");
    }

    [Fact]
    public void Event_IsNoOnesMessage_ItsPeopleOnTheAction()
    {
        var action = new DtoServiceAction { Type = DtoMembershipEventType.Joined, AffectedUserIds = ["7"], ActorUserId = "7" };

        var message = ExportMessages.Event("11", Date, action);

        message.Should().BeEquivalentTo(
            new { MessageId = "11", FromId = "", Date, Text = "", ReactorsFetched = false, ServiceAction = action, GroupedId = "" },
            options => options.ExcludingMissingMembers());
        message.Reactions.Should().BeEmpty();
    }

    [Theory]
    [InlineData("7", "7")]
    [InlineData("", null)]
    public void Unsent_IsNoOnesMessage_WhoTookItBackOnTheEvent(string authorId, string? actorId)
    {
        var message = ExportMessages.Unsent("12", Date, authorId);

        message.Should().BeEquivalentTo(
            new
            {
                MessageId = "12",
                FromId = "",
                Date,
                Text = "",
                ServiceEvent = new { Kind = DtoServiceEventKind.MessageUnsent, ActorUserId = actorId },
                Media = new { Type = DtoMediaType.None },
            },
            options => options.ExcludingMissingMembers());
        message.ServiceAction.Should().BeNull();
        message.Reactions.Should().BeEmpty();
    }

    [Theory]
    [InlineData("\u2764\uFE0F", "\u2764")]
    [InlineData("\u2764", "\u2764")]
    [InlineData("\uFE0F", "")]
    public void NormalizedEmoji_DropsThePresentationSelector(string emoji, string expected) =>
        ReactionEmoji.Normalized(emoji).Should().Be(expected);
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class OwnerStickerPacksViewTests
{
    private static ChatSummary Chat(string id, string name, DialogKind kind, int count) => Summaries.Chat(id, kind: kind) with
    {
        Name = name,
        OwnerStickerPacks =
        [
            new ChatSummaryStickerPack { SetId = 100, AccessHash = 7, Count = count, CoverStickerId = 900, CoverAltEmoji = "🐼", CoverMessageId = $"{id}-cover" },
        ],
    };

    [Fact]
    public void ARow_ReadsItsCoverFromTheChatThePackIsSentToMost_AndLinksThatChat()
    {
        // Arrange
        ChatSummary[] summaries = [Chat("1", "Ann", DialogKind.Private, 3), Chat("2", "Friends", DialogKind.Group, 5)];

        // Act
        var view = new OwnerStickerPacksView(summaries);

        // Assert
        view.StickersCount.Should().Be(8);
        var row = view.Packs.Should().ContainSingle().Subject;
        row.Should().BeEquivalentTo(new
        {
            SetId = 100L,
            AccessHash = 7L,
            CoverStickerId = 900L,
            CoverAltEmoji = "🐼",
            CoverPlace = new MessagePlace(ConversationKind.Group, "2", "2-cover"),
            Stickers = 8,
            Chats = 2,
            TopChatStickers = 5,
        });
        row.TopChat.Name.Should().Be("Friends");
        row.TopChat.IsGroup.Should().BeTrue();
        row.TopChat.ChatKey.Should().Be(GlobalPresentationContext.ChatKey(DialogKind.Group, "2"));
    }
}

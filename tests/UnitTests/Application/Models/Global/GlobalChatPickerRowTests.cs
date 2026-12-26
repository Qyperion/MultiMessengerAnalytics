using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalChatPickerRowTests
{
    private const string ServiceAccountId = "900";

    private static readonly IReadOnlySet<string> ServiceAccounts = new HashSet<string> { ServiceAccountId };

    [Fact]
    public void PickerRowOfDialog_FlagsTheServiceDialogAndBots()
    {
        // Arrange
        var service = new DtoDialog { Id = ServiceAccountId, Recipient = new DtoUser { Id = ServiceAccountId } };
        var bot = new DtoDialog { Id = "42", Recipient = new DtoUser { Id = "42", FirstName = "Bot", IsBot = true }, MessagesCount = 300 };

        // Act
        var serviceRow = GlobalChatPickerRow.Of(service, TestPeople.OwnerId, ServiceAccounts, excludeBots: true, GlobalSummaryState.None, cachedMessagesCount: 0);
        var botRow = GlobalChatPickerRow.Of(bot, TestPeople.OwnerId, ServiceAccounts, excludeBots: true, GlobalSummaryState.None, cachedMessagesCount: 100);

        // Assert
        serviceRow.Should().Match<GlobalChatPickerRow>(row => row.Kind == ConversationKind.Private && row.IsServiceDialog && !row.DefaultIncluded);
        botRow.Should().Match<GlobalChatPickerRow>(row => row.IsBot && !row.DefaultIncluded && row.MessagesToDownload == 200);
    }

    [Fact]
    public void PickerRowOfDialog_NamesTheChatWithOneselfSavedMessages_WithoutTheOwnersPhoto_AndLeavesItUnchecked()
    {
        // Arrange
        var self = new DtoDialog
        {
            Id = TestPeople.OwnerId,
            Recipient = new DtoUser { Id = TestPeople.OwnerId, FirstName = "Ada", Photo = new DtoPhoto { PhotoSrc = "ada.png" } },
        };

        // Act
        var row = GlobalChatPickerRow.Of(self, TestPeople.OwnerId, ServiceAccounts, excludeBots: true, GlobalSummaryState.None, cachedMessagesCount: 0);

        // Assert
        row.Should().Match<GlobalChatPickerRow>(r =>
            r.IsSavedMessages && r.Name == "Saved Messages" && r.PhotoSrc == null && !r.DefaultIncluded);
    }

    [Fact]
    public void PickerRowOfChat_IsAGroup_WithUnknownMembersAsNull_AndAnUntitledOneNamedAsARunNamesIt()
    {
        // Arrange
        var chat = new DtoChat { Id = TestPeople.GroupChatId, Title = string.Empty, MembersCount = 0, MessagesCount = 1_000 };

        // Act
        var row = GlobalChatPickerRow.Of(chat, excludeBots: true, GlobalSummaryState.None, cachedMessagesCount: 0);

        // Assert
        row.Should().Match<GlobalChatPickerRow>(r =>
            r.Kind == ConversationKind.Group && r.Name == User.NamelessDisplayName(TestPeople.GroupChatId) && r.ParticipantsCount == null
            && r.DefaultIncluded);
    }
}

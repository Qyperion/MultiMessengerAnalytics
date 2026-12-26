using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class SavedMessagesTests
{
    private static DtoDialog Dialog(string id) => new() { Id = id, Recipient = new DtoUser { Id = id, FirstName = "Ada" } };

    [Fact]
    public void Is_TheDialogWhosePartnerIsTheOwner_AndNoOther()
    {
        // Act & Assert
        SavedMessages.Is(Dialog(TestPeople.OwnerId), TestPeople.OwnerId).Should().BeTrue();
        SavedMessages.Is(Dialog(TestPeople.PartnerId), TestPeople.OwnerId).Should().BeFalse();
    }

    [Fact]
    public void Is_NeverTrue_WithoutAnOwnerId()
    {
        // Act & Assert
        SavedMessages.Is(Dialog(string.Empty), ownerUserId: null).Should().BeFalse();
        SavedMessages.Is(Dialog(string.Empty), string.Empty).Should().BeFalse();
    }

    [Fact]
    public void Is_OnlyAPrivateConversation_SoAGroupSharingTheOwnersRawIdIsNot()
    {
        // Act & Assert
        SavedMessages.Is(ConversationDescriptor.FromDialog(Dialog(TestPeople.OwnerId)), TestPeople.OwnerId).Should().BeTrue();
        SavedMessages.Is(ConversationDescriptor.FromChat(new DtoChat { Id = TestPeople.OwnerId, Title = "Team" }), TestPeople.OwnerId).Should().BeFalse();
    }

    [Theory]
    [InlineData(ProviderProfile.DefaultOwnChatName)]
    [InlineData("Your own chat")]
    public void TheChatWithOneself_GoesByTheMessengersName_InTheListThePickerAndTheSummaries(string name)
    {
        // Arrange
        var dialog = new DtoDialog { Id = TestPeople.OwnerId, Recipient = new DtoUser { Id = TestPeople.OwnerId, FirstName = "Ada" } };
        var summary = Summaries.Chat(TestPeople.OwnerId) with { Name = "Ada" };

        // Act
        var row = new DialogTableRowViewModel(dialog, TestPeople.OwnerId, name);
        var pickerRow = GlobalChatPickerRow.Of(
            dialog, TestPeople.OwnerId, new HashSet<string>(), excludeBots: true, GlobalSummaryState.None, cachedMessagesCount: 0, name);

        // Assert
        row.Name.Should().Be(name);
        pickerRow.Name.Should().Be(name);
        new ListedChatNames([ConversationDescriptor.FromDialog(dialog)], TestPeople.OwnerId, name).Renamed(summary).Name.Should().Be(name);
        ExportUpdateText.Chats([new ChangedConversation(ConversationKind.Private, TestPeople.OwnerId, "Ada")], TestPeople.OwnerId, name)
            .Should().Be($"1 chat: “{name}”");
    }

    [Fact]
    public async Task AnInstagramExport_NamesTheChatWithOneselfItself()
    {
        // Act
        var provider = await FileImports.OpenAsync(new InstagramDataProvider(new RecordingConversationProviderCache()));

        // Assert
        provider.Profile.OwnChatName.Should().Be("Your own chat");
    }
}

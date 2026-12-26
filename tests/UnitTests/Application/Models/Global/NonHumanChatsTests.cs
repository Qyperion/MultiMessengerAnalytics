using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class NonHumanChatsTests
{
    private const string OwnerId = "42";
    private const string ServiceAccountId = "900";

    private static readonly IReadOnlySet<string> ServiceAccounts = new HashSet<string> { ServiceAccountId };
    private static readonly IReadOnlySet<string> NoServiceAccounts = new HashSet<string>();

    private static DtoDialog Dialog(string id, bool isBot = false) =>
        new() { Id = id, Recipient = new DtoUser { Id = id, IsBot = isBot } };

    private static string PrivateKey(string id) => GlobalPresentationContext.ChatKey(DialogKind.Private, id);

    [Fact]
    public void ChatKeys_HoldBots_TheServiceDialog_AndTheChatWithOneself()
    {
        // Arrange
        var dialogs = new[]
        {
            Dialog("100"),
            Dialog("200", isBot: true),
            Dialog(ServiceAccountId),
            Dialog(OwnerId),
        };

        // Act
        var keys = NonHumanChats.ChatKeys(dialogs, OwnerId, ServiceAccounts);

        // Assert
        keys.Should().BeEquivalentTo([PrivateKey("200"), PrivateKey(ServiceAccountId), PrivateKey(OwnerId)]);
    }

    [Fact]
    public void ChatKeys_OfAMessengerThatListsNoServiceAccounts_HoldNoChatByItsIdAlone()
    {
        // Act
        var keys = NonHumanChats.ChatKeys([Dialog(ServiceAccountId), Dialog("200", isBot: true)], OwnerId, NoServiceAccounts);

        // Assert
        keys.Should().Equal(PrivateKey("200"));
    }

    [Fact]
    public void ChatKeys_AreQualifiedAsPrivate_SoAGroupSharingABotsRawIdStaysHuman()
    {
        // Act
        var keys = NonHumanChats.ChatKeys([Dialog("200", isBot: true)], OwnerId, ServiceAccounts);

        // Assert
        keys.Should().Contain(PrivateKey("200"));
        keys.Should().NotContain(GlobalPresentationContext.ChatKey(DialogKind.Group, "200"));
    }

    [Fact]
    public void ChatKeys_WithoutAnOwnerId_StillHoldBotsAndTheServiceDialog()
    {
        // Act
        var keys = NonHumanChats.ChatKeys(
            [Dialog("100"), Dialog("200", isBot: true), Dialog(ServiceAccountId)], ownerUserId: null, ServiceAccounts);

        // Assert
        keys.Should().Equal(PrivateKey("200"), PrivateKey(ServiceAccountId));
    }

    [Fact]
    public void ChatKeys_BeforeTheConversationListArrives_AreEmpty()
    {
        // Act & Assert
        NonHumanChats.ChatKeys(dialogs: [], OwnerId, ServiceAccounts).Should().BeEmpty();
    }
}

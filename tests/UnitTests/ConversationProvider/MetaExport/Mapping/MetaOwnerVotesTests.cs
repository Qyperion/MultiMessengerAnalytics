using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Mapping;

public class MetaOwnerVotesTests
{
    private const string Owner = "Остап Тестовий";
    private const string Partner = "Pat Partner";
    private const string Member = "Mira Member";

    [Fact]
    public void Told_EveryChatNamingTheSameOwner_IsThatName()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Private(Partner, Owner), [Partner, Owner]);
        votes.Observe(Self(Owner), [Owner]);

        // Assert
        votes.IsTold.Should().BeTrue();
        votes.Told.Should().Be(Owner);
    }

    [Fact]
    public void Told_ChatsNamingDifferentOwners_IsNoOne()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Private(Partner, Owner), [Partner, Owner]);
        votes.Observe(Private(Owner, Partner), [Owner, Partner]);

        // Assert
        votes.IsTold.Should().BeTrue();
        votes.Told.Should().BeNull();
    }

    [Fact]
    public void OnlyGroups_TellNoOwnerButWhoIsInThem()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Group(), [Owner, Partner, Member]);
        votes.Observe(Group(), [Owner, Member]);
        votes.Observe(Group(), [Owner, Partner]);

        // Assert
        votes.IsTold.Should().BeFalse();
        votes.Told.Should().BeNull();
        votes.OnlyMemberOfEveryGroup.Should().Be(Owner);
        votes.IsMemberOfAGroup(Member).Should().BeTrue();
        votes.IsMemberOfAGroup("Someone Else").Should().BeFalse();
    }

    [Fact]
    public void OnlyMemberOfEveryGroup_GroupsSharingTwo_IsNoOne()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Group(), [Owner, Partner, Member]);
        votes.Observe(Group(), [Owner, Partner]);

        // Assert
        votes.OnlyMemberOfEveryGroup.Should().BeNull();
    }

    [Fact]
    public void Derived_ChatsTellingTheOwner_IsTheToldOneWhateverTheGroupsShare()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Group(), [Partner, Member]);
        votes.Observe(Group(), [Partner, Owner]);
        votes.Observe(Private(Partner, Owner), [Partner, Owner]);

        // Assert
        votes.OnlyMemberOfEveryGroup.Should().Be(Partner);
        votes.Derived.Should().Be(Owner);
    }

    [Fact]
    public void Derived_ChatsTellingDifferentOwners_IsNoOneEvenWithAMemberOfEveryGroup()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Group(), [Owner, Member]);
        votes.Observe(Group(), [Owner, Partner]);
        votes.Observe(Private(Partner, Owner), [Partner, Owner]);
        votes.Observe(Private(Owner, Partner), [Owner, Partner]);

        // Assert
        votes.Derived.Should().BeNull();
    }

    [Fact]
    public void Derived_OnlyGroups_IsTheOnlyMemberOfEveryGroup()
    {
        // Arrange
        var votes = new MetaOwnerVotes();

        // Act
        votes.Observe(Group(), [Owner, Partner, Member]);
        votes.Observe(Group(), [Owner, Member]);
        votes.Observe(Group(), [Owner, Partner]);

        // Assert
        votes.Derived.Should().Be(Owner);
    }

    private static MetaChatRoles Private(string partner, string owner) =>
        new(ExportChatShape.WithOnePerson, "1", partner, partner, owner);

    private static MetaChatRoles Self(string owner) => new(ExportChatShape.WithSelf, MetaPeople.IdOf(owner), owner, PartnerName: null, owner);

    private static MetaChatRoles Group() => new(ExportChatShape.Group, "2", "Team", PartnerName: null, OwnerName: null);
}

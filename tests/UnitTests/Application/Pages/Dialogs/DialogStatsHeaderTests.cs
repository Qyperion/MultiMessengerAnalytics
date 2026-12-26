using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Layout;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs.DialogStatsFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class DialogStatsHeaderTests
{
    [Fact]
    public void Header_NamesTheChatWithOneselfSavedMessages()
    {
        // Act & Assert
        BuildComponent(TestPeople.OwnerId, BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId).GetFallbackTitle().Should().Be("Saved Messages");
        BuildComponent(TestPeople.OwnerId, BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId).GetIsSavedMessages().Should().BeTrue();
        BuildComponent("p", BuildPrivate(), TestPeople.OwnerId).GetIsSavedMessages().Should().BeFalse();
    }

    [Fact]
    public void ExportName_IsTheConversationsTitle_ForAGroup_SavedMessages_AndANamelessPartner()
    {
        // Arrange
        var nameless = BuildComponent("p", BuildPrivate());
        nameless.SetDialogs(new DtoDialog { Id = "p", Recipient = new DtoUser { Id = "p" } });

        // Act & Assert
        BuildComponent("g", BuildGroup()).GetExportDialogName().Should().Be("Project Team");
        BuildComponent(TestPeople.OwnerId, BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId).GetExportDialogName().Should().Be("Saved Messages");
        nameless.GetExportDialogName().Should().Be("No name · p");
    }

    [Fact]
    public void YearWrapped_IsOfferedEverywhere_ButSavedMessages_AndAnExportThatCountsNoAuthorAsTheUsers()
    {
        // Act & Assert
        BuildComponent(TestPeople.OwnerId, BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId).GetOffersWrapped().Should().BeFalse();
        BuildComponent("p", BuildPrivate(), TestPeople.OwnerId).GetOffersWrapped().Should().BeTrue();
        BuildComponent("g", BuildGroup(), TestPeople.OwnerId).GetOffersWrapped().Should().BeTrue();
        BuildComponent("g", BuildGroup()).GetOffersWrapped().Should().BeFalse();
    }

    [Fact]
    public void Breadcrumb_LeadsBackToTheListThatHoldsTheDialog()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetParentList().Should().Be(ConversationLists.Groups);
        BuildComponent("b", BuildPrivate(counterpartIsBot: true)).GetParentList().Should().Be(ConversationLists.Bots);
        BuildComponent("p", BuildPrivate()).GetParentList().Should().Be(ConversationLists.PrivateChats);
    }

    [Fact]
    public void GroupHeader_ProjectsKind_ParticipantCount_AndPeriod()
    {
        // Arrange
        var stats = BuildGroup();

        // Act
        var component = BuildComponent("g", stats);

        // Assert
        component.GetIsGroup().Should().BeTrue();
        component.GetAuthorCount().Should().Be(stats.Users.Count);

        var facts = component.GetHeaderFacts();
        facts.Should().HaveCount(5);
        facts[0].Should().Be(component.GetParticipantCountLabel());
        facts[1].Should().Contain(" – ");
        facts[2].Should().StartWith("Last message ", "the fixture's chat ended years ago");
        facts[3].Should().Be("ID g");
        facts[4].Should().Be("Days start at 04:00");
    }

    [Fact]
    public void PrivateHeader_ShowsPeriodAndId_WithoutAParticipantCount()
    {
        // Arrange
        var component = BuildComponent("p", BuildPrivate());

        // Act
        var facts = component.GetHeaderFacts();

        // Assert
        facts.Should().HaveCount(4);
        facts[0].Should().Contain(" – ");
        facts[1].Should().StartWith("Last message ", "the fixture's chat ended years ago");
        facts[2].Should().Be("ID p");
        facts[3].Should().Be("Days start at 04:00");
    }

    [Fact]
    public void Header_OfAChatSilentPastTheLastTwelveMonths_SaysWhenItsLastMessageWas_AndHowLongAgo()
    {
        // Arrange — the last message, at 02:00 on 1 January, belongs to 31 December.
        var component = BuildComponent("p", QuietChat(new DateTime(2019, 1, 1, 2, 0, 0)));

        // Act
        component.UseImport(new DateTime(2022, 6, 1, 12, 0, 0, DateTimeKind.Utc), chatsEndApart: false);

        // Assert
        component.GetHeaderFacts()[1].Should().Be($"Last message {Day(2018, 12, 31)} · 3 years ago");
    }

    [Fact]
    public void Header_OfAChatWithAMessageInTheLastTwelveMonths_HasNoLastMessageFact()
    {
        // Arrange
        var component = BuildComponent("p", QuietChat(new DateTime(2021, 6, 2, 12, 0, 0)));

        // Act
        component.UseImport(new DateTime(2022, 6, 1, 12, 0, 0, DateTimeKind.Utc), chatsEndApart: false);

        // Assert
        component.GetHeaderFacts().Should().NotContain(fact => fact.StartsWith("Last message", StringComparison.Ordinal));
    }

    [Fact]
    public void Header_OfAFileWhoseHistoryEndsWithTheChat_HasNoLastMessageFact()
    {
        // Arrange
        var component = BuildComponent("p", QuietChat(new DateTime(2019, 1, 1, 2, 0, 0)));

        // Act
        component.UseImport(new DateTime(2022, 6, 1, 12, 0, 0, DateTimeKind.Utc), chatsEndApart: true);

        // Assert
        component.GetHeaderFacts().Should().NotContain(fact => fact.StartsWith("Last message", StringComparison.Ordinal));
    }

    private static DialogAnalysisResult QuietChat(DateTime lastMessage) => Analyses.PrivateChat(
        "p",
        "Private",
        [
            TestMessages.Text("1", "u1", new DateTime(2018, 6, 1, 10, 0, 0)),
            TestMessages.Text("2", "u2", new DateTime(2018, 6, 1, 10, 5, 0)),
            TestMessages.Text("3", "u1", lastMessage),
        ],
        TestUsers.AliceAndBob());

    [Fact]
    public void OwnersAvatar_StandsOnTheSideTheTitleNamesTheAccount_InAPrivateChatOnly()
    {
        // Act & Assert — the fixture's chat names Alice first and Bob second.
        BuildComponent("p", BuildPrivate(), CharacterizationDialog.AliceId).GetOwnerAvatar().Should().Be(OwnerAvatarPlace.First);
        BuildComponent("p", BuildPrivate(), CharacterizationDialog.BobId).GetOwnerAvatar().Should().Be(OwnerAvatarPlace.Second);
        BuildComponent("p", BuildPrivate(), TestPeople.OwnerId).GetOwnerAvatar().Should().Be(OwnerAvatarPlace.None);
        BuildComponent("p", BuildPrivate()).GetOwnerAvatar().Should().Be(OwnerAvatarPlace.None);
        BuildComponent("g", BuildGroup(), TestPeople.OwnerId).GetOwnerAvatar().Should().Be(OwnerAvatarPlace.None);
    }

    [Fact]
    public void Header_NamesTheDaysOfTheFirstAndLastMessage_FromTheDayStart_NotTheClock()
    {
        // Arrange — the last message, at 02:00 on 1 January, still belongs to 31 December.
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", new DateTime(2018, 6, 1, 10, 0, 0)),
            TestMessages.Text("2", "u2", new DateTime(2018, 6, 1, 10, 5, 0)),
            TestMessages.Text("3", "u1", new DateTime(2019, 1, 1, 2, 0, 0)),
        ];
        var stats = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());

        // Act
        var component = BuildComponent("p", stats);

        // Assert
        component.GetHeaderFacts()[0].Should().Be(
            $"{Day(2018, 6, 1)} – {Day(2018, 12, 31)}");
    }

    [Fact]
    public void GroupHeader_CallsAuthorsActiveAuthors_WhenTelegramReturnedNoRoster()
    {
        // Arrange
        var stats = BuildGroup();
        var component = BuildComponent("g", stats);

        // Act
        component.SetRoster("g");

        // Assert
        component.GetParticipantCountLabel().Should().Be($"{stats.Users.Count} active authors");
    }

    [Fact]
    public void Private_IsNotTreatedAsGroup()
    {
        // Arrange & Act
        var component = BuildComponent("p", BuildPrivate());

        // Assert
        component.GetIsGroup().Should().BeFalse();
    }

    [Fact]
    public void GroupHeader_CountsTheRosterAsMembers_AndThoseWhoWroteAsAuthors_WhenTheNumbersDiffer()
    {
        // Arrange
        var stats = BuildGroup();
        var component = BuildComponent("g", stats);
        stats.Users.Count.Should().NotBe(3);

        // "g1" already posted; the other two never did, and the rest of the authors have left.

        // Act
        component.SetRoster("g", "g1", "silent-1", "silent-2");

        // Assert
        component.GetMemberCount().Should().Be(3);
        component.GetAuthorCount().Should().Be(stats.Users.Count);
        component.GetParticipantCountLabel().Should().Be($"3 members · {stats.Users.Count} authors");
    }

    [Fact]
    public void GroupHeader_ShowsOneCount_WhenTheRosterIsAsLargeAsTheAuthors()
    {
        // Arrange
        var stats = BuildGroup();
        var component = BuildComponent("g", stats);

        // Act
        component.SetRoster("g", [.. stats.Users.Select(user => user.Id)]);

        // Assert
        component.GetMemberCount().Should().Be(stats.Users.Count);
        component.GetParticipantCountLabel().Should().Be($"{stats.Users.Count} members");
    }

    [Fact]
    public void GroupHeader_ARosterNamingThoseWhoLeft_CountsOnlyItsParticipantsAsMembers()
    {
        // Arrange
        var stats = BuildGroup();
        var component = BuildComponent("g", stats);

        // Act
        component.SetRoster("g", ["g1", "silent-1"], ["left-1"]);

        // Assert
        component.GetMemberCount().Should().Be(2);
    }

    [Fact]
    public void GroupHeader_WithoutAMemberList_CountsOnlyThoseWhoWrote()
    {
        // Arrange
        var stats = BuildGroup();
        var component = BuildComponent("g", stats);
        component.SetRoster("g", "g1", "silent-1", "silent-2");

        // Act
        component.UseProvider(ProviderData.None);

        // Assert
        component.GetMemberCount().Should().Be(0);
        component.GetParticipantCountLabel().Should().Be($"{stats.Users.Count} active authors");
    }

    [Fact]
    public void EmptyChat_OfServiceLinesAlone_SaysNoOneWroteThere_WithoutDatesWrappedOrExport()
    {
        // Arrange
        var component = BuildEmptyComponent("2003", EmptyConversationKind.ServiceLinesOnly, TestPeople.OwnerId);
        component.SetDialogs(new DtoDialog { Id = "2003", Recipient = new DtoUser { Id = "2003", FirstName = "Quinn", LastName = "Quiet" } });

        // Act & Assert
        component.GetEmptyConversationText().Should().Be(
            "No one has written in this chat yet: it holds only lines of the service, such as a pin or a new photo, so there is nothing to analyze.");
        component.GetHeaderFacts().Should().Equal("ID 2003");
        component.GetFallbackTitle().Should().Be("Quinn Quiet");
        component.GetIsGroup().Should().BeFalse();
        component.GetOffersWrapped().Should().BeFalse();
        component.GetOffersExport().Should().BeFalse();
    }

    [Fact]
    public void EmptyGroup_OfServiceLinesAlone_IsAGroupByItsListEntry_WithoutACountOfAuthors()
    {
        // Arrange
        var component = BuildEmptyComponent("4002", EmptyConversationKind.ServiceLinesOnly, TestPeople.OwnerId);
        component.SetChats(new DtoChat { Id = "4002", Title = "Photo club" });

        // Act & Assert
        component.GetEmptyConversationText().Should().Be(
            "No one has written in this group yet: it holds only lines of the service, such as a pin or a new photo, so there is nothing to analyze.");
        component.GetIsGroup().Should().BeTrue();
        component.GetHeaderFacts().Should().Equal("ID 4002");
        component.GetFallbackTitle().Should().Be("Photo club");
        component.GetParentList().Should().Be(ConversationLists.Groups);
    }

    [Fact]
    public void EmptyConversation_WithoutALine_KeepsItsSentence()
    {
        // Act & Assert
        BuildEmptyComponent("g", EmptyConversationKind.NoMessages, TestPeople.OwnerId).GetEmptyConversationText()
            .Should().Be("This conversation has no messages yet, so there are no statistics to show.");
    }

    [Fact]
    public void LoadedChat_OffersItsExport()
    {
        // Act & Assert
        BuildComponent("p", BuildPrivate(), TestPeople.OwnerId).GetOffersExport().Should().BeTrue();
    }

    private static string Day(int year, int month, int day) =>
        new DateTime(year, month, day).ToString("d", CultureInfo.CurrentCulture);
}

using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppChatCastTests
{
    private const string Encryption = "Messages and calls are end-to-end encrypted. Tap to learn more.";

    private static readonly string AlexId = ExportIds.Of("Alex");
    private static readonly string DariaId = ExportIds.Of("Daria");
    private static readonly string OstapId = ExportIds.Of("Ostap");
    private static readonly string OstapAccountId = WhatsAppAccount.IdOfProfile("Ostap");

    [Theory]
    [MemberData(nameof(CallsBySource))]
    public async Task IsMessage_ACall_IsOneOnlyWhereTheChatTellsCalls(byte[] file, bool areCallsMessages)
    {
        // Arrange
        var chat = await ReadAsync(file);
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Act
        var calls = chat.Entries.Where(entry => entry.Kind == WhatsAppEntryKind.Call).Select(cast.IsMessage).ToList();

        // Assert
        calls.Should().NotBeEmpty().And.AllBeEquivalentTo(areCallsMessages);
        chat.Entries.Where(entry => entry.Kind == WhatsAppEntryKind.Message).Should().OnlyContain(entry => cast.IsMessage(entry));
        chat.Entries.Where(entry => entry.Kind == WhatsAppEntryKind.Service).Should().NotContain(entry => cast.IsMessage(entry));
    }

    public static TheoryData<byte[], bool> CallsBySource => new()
    {
        { IPhoneChatOfEveryKind, true },
        { PhoneGroupOfEveryKind, false },
    };

    [Fact]
    public async Task Of_PhoneChatWithBothWriting_IsAChatWithThePersonItIsNamedAfter_TheOtherAuthorItsOwner()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}{Encryption}", $"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.ConversationKind.Should().Be(ConversationKind.Private);
        cast.ConversationId.Should().Be(AlexId);
        cast.Partner!.Id.Id.Should().Be(AlexId);
        cast.Owner.Should().BeEquivalentTo(new { FirstName = "Ostap", FullName = "Ostap" });
        cast.Owner!.Id.Id.Should().Be(OstapAccountId);
        cast.OwnerClue.Should().Be(WhatsAppOwnerClue.OnlyOtherAuthor);
        cast.UserOf("Alex").Should().BeSameAs(cast.Partner);
        cast.UserOf("Ostap").Should().BeSameAs(cast.Owner);
    }

    [Fact]
    public async Task Of_OneAuthorWithNoEvents_OfAGroupKeptUnderTheName_IsThatGroup_WhoseOnlyAuthorTellsNoOwner()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Daria: later"));
        var hikeId = ExportIds.Of(WhatsAppNames.Normalized("Weekend hike"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null, knownChats: [new ExportKnownChat(ConversationKind.Group, hikeId)]);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.ConversationId.Should().Be(hikeId);
        cast.Owner.Should().BeNull("in a group the only author is not told to be the owner");
        cast.Participants.Should().ContainSingle().Which.Id.Id.Should().Be(DariaId);
    }

    [Fact]
    public async Task Of_OneAuthorWithNoEvents_WhereBothAGroupAndAChatWithOnePersonAreKeptUnderTheName_IsReadAsTheFileTellsIt()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap: later"));

        // Act
        var cast = WhatsAppChatCast.Of(
            chat, "Alex", account: null, knownChats: [new ExportKnownChat(ConversationKind.Group, AlexId), new ExportKnownChat(ConversationKind.Private, AlexId)]);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.ConversationId.Should().Be(AlexId);
    }

    [Fact]
    public async Task Of_OneAuthorWithNoEvents_OfTheChatWithOneselfKeptUnderTheName_IsTheChatWithOneself()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap: later note"));
        var nameId = ExportIds.Of("380505550100");

        // Act
        var cast = WhatsAppChatCast.Of(
            chat, "+380 50 555 0100", account: null, knownChats: [new ExportKnownChat(ConversationKind.Private, OstapAccountId, nameId)]);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithSelf);
        cast.ConversationId.Should().Be(OstapAccountId);
        cast.NameId.Should().Be(nameId);
    }

    [Fact]
    public async Task Of_GroupEventsTellTheKind_OverAChatWithOnePersonKeptUnderTheName()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap added Daria", $"{AndroidDate}Daria: hi"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null, knownChats: [new ExportKnownChat(ConversationKind.Private, AlexId)]);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
    }

    [Fact]
    public async Task Of_PhoneChatOnlyThePartnerWroteIn_HasNoOwnerAuthor()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Alex: are you there"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.Owner.Should().BeNull();
        cast.Participants.Should().ContainSingle().Which.Id.Id.Should().Be(AlexId);
    }

    [Fact]
    public async Task Of_PhoneChatOnlyTheOwnerWroteIn_KeepsTheSilentPartnerAmongTheParticipants()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap: hi", $"{AndroidDate}Ostap: are you there"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.Owner!.Id.Id.Should().Be(OstapAccountId);
        cast.Participants.Select(user => user.Id.Id).Should().Equal(OstapAccountId, AlexId);
    }

    [Fact]
    public async Task Of_GroupsEventLine_MakesAGroupOfTwo_AndTellsNoOwner()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap added Alex", $"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.ConversationKind.Should().Be(ConversationKind.Group);
        cast.ConversationId.Should().Be(ExportIds.Of("Weekend hike"));
        cast.Owner.Should().BeNull();
        cast.Partner.Should().BeNull();
        cast.Participants.Select(user => user.Id.Id).Should().Equal(AlexId, OstapId);
    }

    [Fact]
    public async Task Of_GroupOnlyTheOwnerWroteIn_TellsNoOwner_SoTheOneAuthorIsAsked()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap created group \"Weekend hike\"", $"{AndroidDate}Ostap: anyone?"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.Owner.Should().BeNull();
        cast.Participants.Should().ContainSingle().Which.Id.Id.Should().Be(OstapId);
    }

    [Fact]
    public async Task Of_ThreeAuthors_MakeAGroup_WithoutAnyLineOfTheService()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Daria: hi", $"{AndroidDate}Ostap: hi"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.Owner.Should().BeNull();
    }

    [Fact]
    public async Task Of_TwoAuthorsNeitherNamedAsTheChat_MakeAGroup()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Daria: hi", $"{AndroidDate}Ostap: hi"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.Participants.Select(user => user.Id.Id).Should().Equal(DariaId, OstapId);
    }

    [Fact]
    public async Task Of_GroupOfMoreAuthorsThanTheAppAnalyzes_IsALargeGroup()
    {
        // Arrange
        var lines = Enumerable.Range(1, ProviderLimits.MaxGroupMembers + 1).Select(number => $"{AndroidDate}Member {number}: hi").ToArray();
        var chat = await ReadTextAsync(Lines(lines));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Big group", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.IsLargeGroup.Should().BeTrue();
        cast.ConversationKind.Should().Be(ConversationKind.Group);
    }

    [Fact]
    public async Task Of_LineOnlyAChatWithOneselfHas_MakesTheChatWithOneself_UnderTheOwnersId()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines(
            $"{AndroidDate}Messages to yourself are end-to-end encrypted. No one outside of this chat can read them.",
            $"{AndroidDate}Ostap: note"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "+380 50 555 0100", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithSelf);
        cast.ConversationKind.Should().Be(ConversationKind.Private);
        cast.ConversationId.Should().Be(OstapAccountId);
        cast.Partner.Should().BeSameAs(cast.Owner);
        cast.OwnerClue.Should().Be(WhatsAppOwnerClue.OnlyOtherAuthor);
    }

    [Fact]
    public async Task Of_ChatWithOneselfNamedAsItsOneAuthor_StillTellsTheOwner()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Messages to yourself are end-to-end encrypted.", $"{AndroidDate}Ostap: note"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Ostap", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithSelf);
        cast.Owner!.Id.Id.Should().Be(OstapAccountId);
        cast.OwnerClue.Should().Be(WhatsAppOwnerClue.OnlyAuthorOfChatWithSelf);
    }

    [Fact]
    public async Task Of_Web_TheYouWordIsTheOwner_AndAChatWithOneselfReadsAsAChatWithASilentPartner()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Ви: note", $"{WebDate}Ви: another")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "+380 50 555 0100", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.OwnerClue.Should().Be(WhatsAppOwnerClue.YouWord);
        cast.Partner!.Id.Id.Should().Be(ExportIds.Of("380505550100"));
        cast.Participants.Should().HaveCount(2);
    }

    [Fact]
    public async Task Of_Web_NoYouWordAmongTheAuthors_TellsNoOwner_EvenOfAChatOfTwo()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Ty: hi", $"{WebDate}Alex: hello")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Owner.Should().BeNull();
        cast.Shape.Should().Be(ExportChatShape.Group);
    }

    [Fact]
    public async Task Of_IPhone_AuthorNamedAsTheGroupWritingOnlyLinesOfTheService_IsTheChatItself()
    {
        // Arrange
        var text = IPhoneLines(
            $"{IPhoneDate}Weekend hike: {Lrm}Messages and calls are end-to-end encrypted.",
            $"{IPhoneDate}Weekend hike: {Lrm}Ostap created group “Weekend hike”",
            $"{IPhoneDate}Alex: hi",
            $"{IPhoneDate}Ostap: hello");
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, text));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.Participants.Select(user => user.Id.Id).Should().Equal(AlexId, OstapId);
    }

    [Fact]
    public async Task Of_TheSameNameWrittenAsAStrangerAndAsAContact_IsOnePerson()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}~\u202FDaria: hi", $"{AndroidDate}Daria: hi again", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Daria", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.UserOf("~\u202FDaria").Should().BeSameAs(cast.UserOf("Daria")).And.BeSameAs(cast.Partner);
        cast.Partner!.FirstName.Should().Be("Daria");
    }
}

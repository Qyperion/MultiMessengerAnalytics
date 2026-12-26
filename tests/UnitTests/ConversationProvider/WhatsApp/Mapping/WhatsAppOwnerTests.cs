using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

/// <summary>An owner told wrong credits the account with someone else's messages, so every way a file tells
/// its owner, and every order of files in a session, is held here.</summary>
public class WhatsAppOwnerTests
{
    private static readonly string OstapAccountId = WhatsAppAccount.IdOfProfile("Ostap");
    private static readonly string PetroAccountId = WhatsAppAccount.IdOfProfile("Petro");

    private static readonly DtoUser PhoneOwner = ExportUsers.OfDisplayName(OstapAccountId, "Ostap");

    // A session of Web's files that a phone's file then named.
    private static readonly DtoUser NamedWebOwner = ExportUsers.OfDisplayName(WhatsAppAccount.WebOwnerId, "Ostap");

    [Fact]
    public void AccountOf_SessionOfWebsFilesAlone_KnowsNoProfileName()
    {
        // Act
        var account = WhatsAppAccount.Of(WhatsAppAccount.WebOwner);

        // Assert
        account!.Owner.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
        account.Owner.FullName.Should().Be("You");
        account.ProfileName.Should().BeNull();
    }

    [Fact]
    public void AccountOf_SessionAPhonesFileNamed_KnowsItsProfileName_WhateverItsId()
    {
        // Act
        var accounts = new[] { WhatsAppAccount.Of(PhoneOwner), WhatsAppAccount.Of(NamedWebOwner) };

        // Assert
        accounts.Should().AllSatisfy(account => account!.ProfileName.Should().Be("Ostap"));
    }

    [Fact]
    public void AccountOf_AnOwnerTheUserPicked_KnowsNoProfileName_ButKeepsTheAuthorsId()
    {
        // Arrange — Web's word for "you" in a language no list knows, picked among a group's authors.
        var picked = ExportUsers.OfDisplayName(ExportIds.Of("вы"), "Вы");

        // Act
        var account = WhatsAppAccount.Of(picked, isPicked: true);

        // Assert
        account!.Owner.Id.Id.Should().Be(picked.Id.Id);
        account.ProfileName.Should().BeNull();
    }

    [Fact]
    public void AccountOf_NoOwnerOrOneWithNoId_IsNoAccount()
    {
        // Act
        var accounts = new[] { WhatsAppAccount.Of(null), WhatsAppAccount.Of(new DtoUser { Id = string.Empty, FirstName = "WhatsApp export" }) };

        // Assert
        accounts.Should().AllSatisfy(account => account.Should().BeNull());
    }

    [Fact]
    public async Task WebChat_FirstFile_CreditsTheYouWordToWebsAccount()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Alex: hi", $"{WebDate}Ви: hello")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.UserOf("Ви").Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
        cast.Owner!.FullName.Should().Be("You");
        cast.AccountOwner.Should().BeSameAs(cast.Owner);
        cast.IsOwnerNamed.Should().BeFalse();
        cast.UserOf("Alex").Id.Id.Should().Be(ExportIds.Of("Alex"));
    }

    [Fact]
    public async Task WebGroup_FirstFile_CreditsTheYouWordToWebsAccount()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Alex: hi", $"{WebDate}Daria: hi", $"{WebDate}You: hello")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.Group);
        cast.UserOf("You").Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
    }

    [Fact]
    public async Task WebChatWithOneself_IsAChatWithASilentPartner_TheOwnerWebsAccount()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Ви: note")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "+380 50 555 0100", account: null);

        // Assert
        cast.Shape.Should().Be(ExportChatShape.WithOnePerson);
        cast.Owner!.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
        cast.Partner!.Id.Id.Should().NotBe(WhatsAppAccount.WebOwnerId);
    }

    [Fact]
    public async Task WebChatTheOwnerWroteNothingIn_IsStillWebsAccounts_ThoughNoAuthorIsTheOwner()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Alex: hi")));

        // Act
        var first = WhatsAppChatCast.Of(chat, "Alex", account: null);
        var later = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(PhoneOwner));

        // Assert
        first.Owner.Should().BeNull();
        first.AccountOwner!.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
        later.AccountOwner!.Id.Id.Should().Be(OstapAccountId);
    }

    [Fact]
    public async Task PhoneChat_FirstFile_OwnerIsTheAuthorWhoIsNotThePartner_UnderTheIdOfTheirName()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", account: null);

        // Assert
        cast.Owner!.Id.Id.Should().Be(OstapAccountId);
        cast.IsOwnerNamed.Should().BeTrue();
    }

    [Fact]
    public async Task PhoneChat_OnlyThePartnerWrote_TellsNoOwner_NotThePartner()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(PhoneOwner));

        // Assert
        cast.Owner.Should().BeNull();
        cast.AccountOwner.Should().BeNull();
        cast.UserOf("Alex").Id.Id.Should().Be(ExportIds.Of("Alex"));
    }

    [Fact]
    public async Task PhoneGroup_FirstFile_TellsNoOwner_SoTheAuthorsAreAsked()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap added Alex", $"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", account: null);

        // Assert
        cast.Owner.Should().BeNull();
        cast.AccountOwner.Should().BeNull();
    }

    [Fact]
    public async Task PhoneGroup_LaterFile_OwnerIsTheAuthorCalledByTheProfilesName_UnderTheSessionsId()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Ostap added Alex", $"{AndroidDate}Alex: hi", $"{AndroidDate}~\u202FOstap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Weekend hike", WhatsAppAccount.Of(NamedWebOwner));

        // Assert
        cast.OwnerClue.Should().Be(WhatsAppOwnerClue.ProfileName);
        cast.UserOf("~\u202FOstap").Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
        cast.UserOf("Alex").Id.Id.Should().Be(ExportIds.Of("Alex"));
    }

    [Fact]
    public async Task WebChat_AfterAPhonesFile_CreditsTheYouWordToTheSessionsOwner()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Alex: hi", $"{WebDate}Ви: hello")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(PhoneOwner));

        // Assert
        cast.Owner.Should().BeEquivalentTo(PhoneOwner);
        cast.UserOf("Ви").Id.Id.Should().Be(OstapAccountId);
    }

    [Fact]
    public async Task PhoneChat_AfterWebsFilesAlone_NamesWebsAccountByTheProfilesName()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(WhatsAppAccount.WebOwner));

        // Assert
        cast.Owner.Should().BeEquivalentTo(NamedWebOwner);
        cast.IsOwnerNamed.Should().BeTrue();
        cast.UserOf("Ostap").Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
    }

    [Fact]
    public async Task PhoneChat_AfterAPhonesFileOfTheSameProfile_KeepsTheSessionsOwner()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(NamedWebOwner));

        // Assert
        cast.Owner.Should().BeEquivalentTo(NamedWebOwner);
    }

    [Fact]
    public async Task PhoneChat_OfAnotherProfileName_KeepsAnIdOfItsOwn_ForTheCorpusToTurnDown()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Petro: hello"));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(PhoneOwner));

        // Assert
        cast.Owner!.Id.Id.Should().Be(PetroAccountId);
        cast.Owner.FullName.Should().Be("Petro");
        cast.IsOwnerNamed.Should().BeTrue();
    }

    [Fact]
    public async Task WebGroupOfAnUnknownYouWord_TellsNoOwner_FirstFileOrLater()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Alex: hi", $"{WebDate}Ty: czesc")));

        // Act
        var first = WhatsAppChatCast.Of(chat, "Alex", account: null);
        var later = WhatsAppChatCast.Of(chat, "Alex", WhatsAppAccount.Of(PhoneOwner));

        // Assert
        first.Shape.Should().Be(ExportChatShape.Group);
        first.Owner.Should().BeNull();
        first.AccountOwner.Should().BeNull();
        later.Owner.Should().BeNull();
        later.UserOf("Ty").Id.Id.Should().Be(ExportIds.Of("Ty"));
    }

    [Fact]
    public async Task WebChat_PartnerOfTheProfilesName_IsNotTheOwner_AndKeepsAnIdOfTheirOwn()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}Ostap: hi", $"{WebDate}Ви: hello")));

        // Act
        var cast = WhatsAppChatCast.Of(chat, "Ostap", WhatsAppAccount.Of(PhoneOwner));

        // Assert
        cast.OwnerClue.Should().Be(WhatsAppOwnerClue.YouWord);
        cast.UserOf("Ви").Should().BeSameAs(cast.Owner);
        cast.UserOf("Ostap").Should().BeSameAs(cast.Partner);
        cast.Partner!.Id.Id.Should().Be(ExportIds.Of("Ostap")).And.NotBe(cast.Owner!.Id.Id);
        cast.ConversationId.Should().NotBe(OstapAccountId);
    }
}

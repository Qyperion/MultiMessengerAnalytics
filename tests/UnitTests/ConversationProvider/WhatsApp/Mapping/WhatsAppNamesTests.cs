using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Text;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppNamesTests
{
    [Theory]
    [InlineData("Daria Stone", "Daria Stone")]
    [InlineData("\u200EDaria Stone\u200E", "Daria Stone")]
    [InlineData("~\u202FDaria Stone", "Daria Stone")]
    [InlineData("~ Daria  \u00A0Stone ", "Daria Stone")]
    [InlineData("\u202A+380\u00A050\u00A0555\u00A00100\u202C", "380505550100")]
    [InlineData("+1 (555) 010-0199", "15550100199")]
    [InlineData("\u202A+1\u00A0(555)\u00A0010\u20110199\u202C", "15550100199")]
    [InlineData("1-2", "1-2")]
    [InlineData("Team 2026", "Team 2026")]
    public void Normalized_PutsTheNameInItsOneForm(string name, string expected)
    {
        // Act
        var normalized = WhatsAppNames.Normalized(name);

        // Assert
        normalized.Should().Be(expected.Normalize());
    }

    [Fact]
    public void Normalized_ComposesTheLettersAFileWritesDecomposed()
    {
        // Act
        var normalized = WhatsAppNames.Normalized("Ol\u0406\u0308a");

        // Assert
        normalized.Should().Be("Ol\u0407a");
    }

    [Fact]
    public async Task ChatName_Web_IsTheMarkdownTitleAfterTheExportsWords()
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(MessageOf(WhatsAppSource.Web, "hi"), "# Експорт бесіди WhatsApp: Daria Stone\n"));

        // Act
        var name = WhatsAppChatName.Of(chat, uploadedName: null).Name;

        // Assert
        name.Should().Be("Daria Stone");
    }

    [Theory]
    [InlineData("Trip: Alps.zip", "Trip: Alps")]
    [InlineData("Trip: Alps (1).zip", "Trip: Alps")]
    [InlineData(null, "chat export: Trip: Alps")]
    public async Task ChatName_Web_UploadedNameThatEndsTheTitle_SettlesWhereTheExportsWordsEnd(string? uploadedName, string expected)
    {
        // Arrange
        var chat = await ReadAsync(WebArchive(MessageOf(WhatsAppSource.Web, "hi"), "# WhatsApp: chat export: Trip: Alps\n"));

        // Act
        var name = WhatsAppChatName.Of(chat, uploadedName).Name;

        // Assert
        name.Should().Be(expected);
    }

    [Theory]
    [InlineData("WhatsApp Chat with Daria Stone.txt", "renamed.zip", "Daria Stone")]
    [InlineData("Бесіда WhatsApp із користувачем Daria Stone.txt", "Stone.zip", "Daria Stone")]
    [InlineData("Czat WhatsApp z Daria Stone.txt", "Daria Stone (2).zip", "Daria Stone")]
    [InlineData("Czat WhatsApp z Daria Stone.txt", null, "Czat WhatsApp z Daria Stone")]
    [InlineData("Archive/WhatsApp Chat with Daria Stone.txt", "Archive.zip", "Daria Stone")]
    [InlineData("WhatsApp Chat with Alex (1).txt", "Archive.zip", "Alex")]
    [InlineData("WhatsApp Chat with Team (2).txt", "WhatsApp Chat with Team (2).zip", "Team (2)")]
    public async Task ChatName_Android_IsTheTextsNameAfterTheWordsOfItsLanguage_OrTheUploadedNameItEndsWith(
        string textName, string? uploadedName, string expected)
    {
        // Arrange
        var chat = await ReadAsync(Archive((textName, Utf8(MessageOf(WhatsAppSource.Android, "hi")))));

        // Act
        var name = WhatsAppChatName.Of(chat, uploadedName).Name;

        // Assert
        name.Should().Be(expected);
    }

    [Theory]
    [InlineData("WhatsApp Chat - Daria Stone.zip", "Daria Stone")]
    [InlineData("WhatsApp Chat - Daria Stone (1).zip", "Daria Stone")]
    [InlineData("Daria Stone.zip", "Daria Stone")]
    [InlineData("_chat.zip", "Daria Stone")]
    [InlineData("_chat (1).zip", "Daria Stone")]
    [InlineData("_chat 2.zip", "Daria Stone")]
    [InlineData("Team (2).zip", "Team (2)")]
    [InlineData(null, "Daria Stone")]
    public async Task ChatName_IPhone_IsTheArchivesNameAfterTheExportsWords_ElseTheAuthorOfTheFirstLine(string? uploadedName, string expected)
    {
        // Arrange
        var text = IPhoneLines($"{IPhoneDate}Daria Stone: {Lrm}Messages and calls are end-to-end encrypted.", $"{IPhoneDate}Alex: hi");
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, text));

        // Act
        var name = WhatsAppChatName.Of(chat, uploadedName).Name;

        // Assert
        name.Should().Be(expected);
    }

    [Fact]
    public async Task ChatName_IPhone_UploadedUnderADecomposedName_IsTheNameAsTheLinesWriteIt()
    {
        // Arrange
        var text = IPhoneLines($"{IPhoneDate}Marta Zoë: {Lrm}Messages and calls are end-to-end encrypted.", $"{IPhoneDate}Alex: hi");
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, text));
        var decomposed = "WhatsApp Chat - Marta Zoë.zip".Normalize(NormalizationForm.FormD);

        // Act
        var name = WhatsAppChatName.Of(chat, decomposed).Name;

        // Assert
        name.Should().Be("Marta Zoë".Normalize(NormalizationForm.FormC));
    }

    [Theory]
    [InlineData("WhatsApp Chat with Daria Stone.txt", "Daria Stone")]
    [InlineData("Daria Stone.txt", "Daria Stone")]
    [InlineData("WhatsApp Chat with Alex (1).txt", "Alex")]
    [InlineData("WhatsApp Chat with Team (2).txt", "Team (2)")]
    [InlineData(null, WhatsAppChatName.Fallback)]
    public async Task ChatName_BareAndroidText_IsTheUploadedNameAfterTheExportsWords(string? uploadedName, string expected)
    {
        // Arrange
        var chat = await ReadTextAsync(MessageOf(WhatsAppSource.Android, "hi"));

        // Act
        var name = WhatsAppChatName.Of(chat, uploadedName).Name;

        // Assert
        name.Should().Be(expected);
    }

    [Theory]
    [InlineData("WhatsApp Chat mit Alex", "Alex")]
    [InlineData("WhatsApp Chat mit Alex (1)", "Alex")]
    [InlineData("Чат WhatsApp с контактом Alex", "Alex")]
    [InlineData("Чат WhatsApp с контактом Alex (2)", "Alex")]
    [InlineData("WhatsApp Chat with Alex", "Alex")]
    [InlineData("Бесіда WhatsApp із користувачем Alex", "Alex")]
    [InlineData("WhatsApp Chat mit Daria", "WhatsApp Chat mit Daria")]
    [InlineData("WhatsApp Chat mit Malex", "WhatsApp Chat mit Malex")]
    public async Task ChatName_AfterWordsOfALanguageNoListKnows_IsTheAuthorItEndsWith(string textName, string expected)
    {
        // Arrange
        var text = Utf8(Lines("19.11.26, 20:21 - Alex: hallo", "19.11.26, 20:22 - Ostap: servus"));

        // Act
        var ofTheText = WhatsAppChatName.Of(await ReadAsync(text), textName + ".txt").Name;
        var ofTheArchive = WhatsAppChatName.Of(await ReadAsync(Archive((textName + ".txt", text))), textName + ".zip").Name;

        // Assert
        ofTheText.Should().Be(expected);
        ofTheArchive.Should().Be(expected);
    }

    [Fact]
    public async Task ChatName_ThatTwoAuthorsNamesEnd_IsTheLongerOne()
    {
        // Arrange
        var chat = await ReadTextAsync(Lines("19.11.26, 20:21 - Daria Stone: hallo", "19.11.26, 20:22 - Stone: servus"));

        // Act
        var name = WhatsAppChatName.Of(chat, "WhatsApp Chat mit Daria Stone.txt").Name;

        // Assert
        name.Should().Be("Daria Stone");
    }

    [Theory]
    [InlineData("19.11.26, 20:23 - Daria: hey")]
    [InlineData("19.11.26, 20:23 - Ostap added Daria")]
    public async Task ChatName_OfAGroupThatEndsWithAnAuthorsName_StaysWhole(string whatMakesItAGroup)
    {
        // Arrange
        var chat = await ReadTextAsync(Lines("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello", whatMakesItAGroup));

        // Act
        var name = WhatsAppChatName.Of(chat, "Похід з Alex.txt").Name;

        // Assert
        name.Should().Be("Похід з Alex");
    }

    [Theory]
    [InlineData("WhatsApp Chat with Team (2).txt", "Team (2)", "Team")]
    [InlineData("WhatsApp Chat with Team.txt", "Team", null)]
    [InlineData("WhatsApp Chat with Alex (2).txt", "Alex", null)]
    public async Task ChatName_UploadedNameEndingInANumber_LeavesTheNumberToTheKnownChats_UnlessAnAuthorGoesByTheRest(
        string uploadedName, string expected, string? expectedWithoutNumber)
    {
        // Arrange
        var chat = await ReadTextAsync(MessageOf(WhatsAppSource.Android, "hi"));

        // Act
        var title = WhatsAppChatName.Of(chat, uploadedName);

        // Assert
        title.Should().Be(new WhatsAppChatTitle(expected, expectedWithoutNumber));
        title.CopyOfNameId.Should().Be(expectedWithoutNumber is null ? null : ExportIds.Of(expectedWithoutNumber));
    }
}

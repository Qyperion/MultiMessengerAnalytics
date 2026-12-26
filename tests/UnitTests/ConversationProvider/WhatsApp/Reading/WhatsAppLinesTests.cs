using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Reading;

public class WhatsAppLinesTests
{
    [Fact]
    public async Task ReadAsync_LinesWithoutADate_GoOnTheMessageBeforeThem()
    {
        // Act
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: first line", "second line", "", "fourth line", $"{AndroidDate}Daria: next"));

        // Assert
        chat.Entries.Select(entry => entry.Text).Should().Equal("first line\nsecond line\n\nfourth line", "next");
    }

    [Fact]
    public async Task ReadAsync_LineDatedInAnotherLook_GoesOnTheMessageBeforeIt()
    {
        // Act
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: look", "19/11/2026, 20:22 - Daria: quoted from elsewhere"));

        // Assert
        chat.Entries.Should().ContainSingle().Which.Text.Should().Be("look\n19/11/2026, 20:22 - Daria: quoted from elsewhere");
    }

    [Fact]
    public async Task ReadAsync_TimesFollowTheOrderOfDayAndMonthAllTheDatesTell()
    {
        // Act
        var chat = await ReadTextAsync(Lines("10/03/2026, 08:00 - Alex: a", "11/03/2026, 08:00 - Alex: b", "01/04/2026, 08:15 - Alex: c"));

        // Assert
        chat.Entries.Select(entry => entry.Time).Should().Equal(
            new DateTime(2026, 3, 10, 8, 0, 0), new DateTime(2026, 3, 11, 8, 0, 0), new DateTime(2026, 4, 1, 8, 15, 0));
        chat.Diagnostics.IsDateOrderGuessed.Should().BeFalse();
    }

    [Fact]
    public async Task ReadAsync_NothingTellsDayFromMonth_TheGuessAndTheUnknownMarkerOfTheHalfOfTheDayAreCounted()
    {
        // Act
        var chat = await ReadTextAsync(Lines("05/06/2026, 8:00 zz - Alex: hi"));

        // Assert
        chat.Diagnostics.IsDateOrderGuessed.Should().BeTrue();
        chat.Diagnostics.UnknownHalfDayMarkers.Should().Equal("zz");
    }

    [Fact]
    public async Task ReadAsync_ALineWhoseDateDoesNotExist_GoesOnTheMessageBeforeIt_AsItWasWritten()
    {
        // Act
        var chat = await ReadTextAsync(Lines(
            "25/12/2023, 10:00 - Alex: look what she wrote:", "12/25/2023, 09:15 - Bob: hi", "second line", "12/25/2023, 09:16 - Bob left",
            "25/12/2023, 10:01 - Daria: funny"));

        // Assert
        chat.Entries.Select(entry => (entry.Time, entry.Author, entry.Text)).Should().Equal(
            (new DateTime(2023, 12, 25, 10, 0, 0), "Alex",
                "look what she wrote:\n12/25/2023, 09:15 - Bob: hi\nsecond line\n12/25/2023, 09:16 - Bob left"),
            (new DateTime(2023, 12, 25, 10, 1, 0), "Daria", "funny"));
    }

    [Fact]
    public async Task ReadAsync_OnePastedDate_DoesNotTurnTheOthersAround()
    {
        // Act
        var chat = await ReadTextAsync(Lines(
            "12/25/2023, 10:00 - Alex: a", "25/12/2023, 09:15 - Bob: pasted", "12/26/2023, 08:00 - Alex: b", "1/2/2024, 08:00 - Alex: c"));

        // Assert
        chat.Entries.Select(entry => entry.Time).Should().Equal(
            new DateTime(2023, 12, 25, 10, 0, 0), new DateTime(2023, 12, 26, 8, 0, 0), new DateTime(2024, 1, 2, 8, 0, 0));
        chat.Entries[0].Text.Should().Be("a\n25/12/2023, 09:15 - Bob: pasted");
    }

    [Fact]
    public async Task ReadAsync_Web_ALineOfTheOtherOrderOfDayAndMonth_StaysTextToo()
    {
        // Act
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.Web, Lines(
            $"{WebDate}Alex: look:", "[25/12/23, 9:15:00 AM] Bob: hi", $"{WebDate}Daria: ok")));

        // Assert
        chat.Entries.Select(entry => entry.Text).Should().Equal("look:\n[25/12/23, 9:15:00 AM] Bob: hi", "ok");
    }

    [Fact]
    public async Task ReadAsync_ALineOfAYearBeforeWhatsApp_StaysText_InsteadOfTurningTheChatDown()
    {
        // Act
        var chat = await ReadTextAsync(Lines("13/01/2026, 08:00 - Alex: an old log:", "13/01/1997, 09:00 - operator: hi", "13/01/2026, 08:01 - Alex: wow"));

        // Assert
        chat.Entries.Select(entry => entry.Text).Should().Equal("an old log:\n13/01/1997, 09:00 - operator: hi", "wow");
    }

    [Fact]
    public async Task ReadAsync_ALineWhoseDateDoesNotExist_WithNoMessageBeforeIt_CountsAmongTheLinesBeforeTheFirstDate()
    {
        // Act
        var chat = await ReadTextAsync(Lines("31/02/2026, 08:00 - Alex: a", "01/03/2026, 09:00 - Alex: b"));

        // Assert
        chat.Entries.Should().ContainSingle().Which.Text.Should().Be("b");
        chat.Diagnostics.PreambleLines.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_MostDatesDoNotExist_IsTurnedDown()
    {
        // Act
        var reading = async () => await ReadTextAsync(Lines(
            "13/01/2026, 08:00 - Alex: a", "31/02/2026, 09:00 - Alex: b", "14/01/2026, 25:00 - Alex: c"));

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>())
            .Which.Should().Match<WhatsAppFormatException>(ex =>
                ex.Problem == WhatsAppFormatProblem.UnreadableDates && ex.Reason == FileImportRejection.UnreadableDates);
    }

    [Theory]
    [InlineData("[25/3/2567 BE, 23:15:34] ")]
    [InlineData("[18/3/1404, 14:56:01] ")]
    public async Task ReadAsync_YearOfAnotherCalendar_IsTurnedDown(string date)
    {
        // Act
        var reading = async () => await ReadTextAsync(IPhoneLines($"{date}Alex: hi"));

        // Assert
        (await reading.Should().ThrowAsync<WhatsAppFormatException>()).Which.Problem.Should().Be(WhatsAppFormatProblem.OtherCalendar);
    }

    [Theory]
    [InlineData(WhatsAppSource.Android)]
    [InlineData(WhatsAppSource.Web)]
    public async Task ReadAsync_LineThatLooksLikeAMessagesStart_BecomesOne_ForThereIsNoGuardOfTimeGoingBack(WhatsAppSource source)
    {
        // Arrange
        var date = source == WhatsAppSource.Android ? AndroidDate : WebDate;
        var quoted = source == WhatsAppSource.Android ? "18.11.26, 09:00 - " : "[11/18/26, 9:00:00 AM] ";
        var text = Lines($"{date}Alex: look what you wrote:", $"{quoted}Daria: an old message");

        // Act
        var chat = await ReadAsync(ArchiveOf(source, text));

        // Assert
        chat.Entries.Select(entry => (entry.Author, entry.Text)).Should().Equal(("Alex", "look what you wrote:"), ("Daria", "an old message"));
    }

    [Fact]
    public async Task ReadAsync_IPhone_LineAfterABareLineFeed_StaysInTheMessage_HoweverItLooks()
    {
        // Arrange
        var text = IPhoneLines(
            $"{IPhoneDate}Daria: hi",
            $"{IPhoneDate}Alex: look what you wrote:\n[18.11.26, 09:00:00] Daria: an old message",
            $"{IPhoneDate}Daria: right");

        // Act
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, text));

        // Assert
        chat.Entries.Select(entry => entry.Text).Should().Equal("hi", "look what you wrote:\n[18.11.26, 09:00:00] Daria: an old message", "right");
    }

    [Fact]
    public async Task ReadAsync_IPhoneTextWithoutCarriageReturns_IsToldApartAsAndroidIs()
    {
        // Act
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, Lines($"{IPhoneDate}Alex: one", "more of it", $"{IPhoneDate}Daria: two")));

        // Assert
        chat.Entries.Select(entry => entry.Text).Should().Equal("one\nmore of it", "two");
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "19.11.26, 20:21 - You created group \"Hike\"")]
    [InlineData(WhatsAppSource.Web, "[11/19/26, 8:21:47 PM] - You added Daria")]
    [InlineData(WhatsAppSource.Web, "[11/19/26, 8:21:47 PM] - [Системне сповіщення]")]
    public async Task ReadAsync_LineOfTheService_NamesNoAuthor(WhatsAppSource source, string line)
    {
        // Act
        var chat = await ReadAsync(ArchiveOf(source, Lines(line)));

        // Assert
        chat.Entries.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Service, Author = (string?)null });
    }

    [Fact]
    public async Task ReadAsync_AndroidLineOfTheServiceWithAColonInside_StaysOne()
    {
        // Act
        var chat = await ReadTextAsync(Lines($"{AndroidDate}You changed the subject from \"Work: team\" to \"Work: all\""));

        // Assert
        chat.Entries.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Kind = WhatsAppEntryKind.Service, Author = (string?)null, Service = WhatsAppServiceKind.GroupEvent });
    }

    [Fact]
    public async Task ReadAsync_AndroidWouldBeAuthorTooLongForAName_IsALineOfTheService()
    {
        // Act
        var chat = await ReadTextAsync(Lines($"{AndroidDate}{new string('x', 61)}: something new"));

        // Assert
        chat.Entries.Single().Kind.Should().Be(WhatsAppEntryKind.Service);
    }

    [Fact]
    public async Task ReadAsync_AndroidMessageOfSomeone_EndingAsALineOfTheServiceDoes_StaysTheirs()
    {
        // Act
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Taras: I added sugar", $"{AndroidDate}Alex: and Taras left"));

        // Assert
        chat.Entries.Select(entry => (entry.Kind, entry.Author)).Should().Equal(
            (WhatsAppEntryKind.Message, "Taras"), (WhatsAppEntryKind.Message, "Alex"));
    }

    [Theory]
    [InlineData(WhatsAppSource.Android)]
    [InlineData(WhatsAppSource.Web)]
    [InlineData(WhatsAppSource.IPhone)]
    public async Task ReadAsync_NameWithAColonInIt_LosesItsEndToTheText_TheFirstColonParting(WhatsAppSource source)
    {
        // Act
        var entry = await ReadMessageAsync(source, "it's me: hi");

        // Assert
        entry.Should().BeEquivalentTo(new { Author = "Alex", Text = "it's me: hi" });
    }

    [Fact]
    public async Task ReadAsync_IPhoneLineOfTheService_HasAnAuthor_ItsTextStartingWithAMarkOfDirection()
    {
        // Arrange
        var text = IPhoneLines(
            $"{IPhoneDate}Hike: {Lrm}Messages and calls are end-to-end encrypted. No one outside of this chat can read them.",
            $"{IPhoneDate}Hike: {Lrm}You created group “Hike”",
            $"{IPhoneDate}{Lrm}Bob created this group");

        // Act
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, text));

        // Assert
        chat.Entries.Select(entry => (entry.Kind, entry.Author, entry.Service)).Should().Equal(
            (WhatsAppEntryKind.Service, "Hike", WhatsAppServiceKind.Other),
            (WhatsAppEntryKind.Service, "Hike", WhatsAppServiceKind.GroupEvent),
            (WhatsAppEntryKind.Service, null, WhatsAppServiceKind.GroupEvent));
    }

    [Fact]
    public async Task ReadAsync_WebPreamble_IsNoEntry_AndItsLineOfACutShortExportIsNoted()
    {
        // Arrange
        var text = Lines(
            "Some earlier messages may not be available.",
            "Messages and calls are end-to-end encrypted.",
            $"{WebDate}- Messages and calls are end-to-end encrypted. Tap to learn more.",
            $"{WebDate}You: hi");

        // Act
        var chat = await ReadAsync(WebArchive(text));

        // Assert
        chat.Entries.Select(entry => entry.Kind).Should().Equal(WhatsAppEntryKind.Service, WhatsAppEntryKind.Message);
        chat.Diagnostics.PreambleLines.Should().Be(2);
        chat.Diagnostics.IsCutShort.Should().BeTrue();
    }

    [Fact]
    public async Task ReadAsync_EmptyTextBeforeTheAuthorsMediaOfTheSameMinute_IsAnAlbumsWrapper_ElseMediaThatNeverCame()
    {
        // Arrange
        var text = Lines(
            $"{AndroidDate}Alex: ",
            $"{AndroidDate}Alex: <Media omitted>",
            $"{AndroidDate}Alex: <Media omitted>",
            $"{AndroidDate}Alex: ",
            $"{AndroidDate}Daria: <Media omitted>",
            "19.11.26, 20:30 - Daria: ",
            "19.11.26, 20:31 - Daria: <Media omitted>");

        // Act
        var chat = await ReadTextAsync(text);

        // Assert
        chat.Entries.Select(entry => (entry.Kind, entry.Media)).Should().Equal(
            (WhatsAppEntryKind.AlbumWrapper, WhatsAppMedia.None),
            (WhatsAppEntryKind.Message, WhatsAppMedia.Other),
            (WhatsAppEntryKind.Message, WhatsAppMedia.Other),
            (WhatsAppEntryKind.Message, WhatsAppMedia.Other),
            (WhatsAppEntryKind.Message, WhatsAppMedia.Other),
            (WhatsAppEntryKind.Message, WhatsAppMedia.Other),
            (WhatsAppEntryKind.Message, WhatsAppMedia.Other));
    }

    [Fact]
    public async Task ReadAsync_LineTooLongToHold_KeepsItsStart_AndIsCounted()
    {
        // Arrange
        var longText = new string('a', TextLineReader.DefaultMaxLineBytes + 100);

        // Act
        var chat = await ReadTextAsync(Lines($"{AndroidDate}Alex: {longText}", $"{AndroidDate}Daria: next"));

        // Assert
        chat.Entries.Should().HaveCount(2);
        chat.Entries[0].Text.Should().StartWith("aaaa").And.HaveLength(TextLineReader.DefaultMaxLineBytes - AndroidDate.Length - "Alex: ".Length);
        chat.Diagnostics.CutLines.Should().Be(1);
    }
}

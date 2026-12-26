using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class FileImportTextTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Fact]
    public void Taken_NamesEveryKindThatCame_AndLeavesOutTheRest()
    {
        // Act & Assert
        FileImportText.Taken(new FileImportSummary { PrivateChats = 122, Groups = 39, Channels = 4 })
            .Should().Be("122 private chats, 39 groups and 4 channels");
        FileImportText.Taken(new FileImportSummary { PrivateChats = 1, Channels = 2 }).Should().Be("1 private chat and 2 channels");
        FileImportText.Taken(new FileImportSummary { Groups = 1 }).Should().Be("1 group");
    }

    [Fact]
    public void GroupEvents_AreNamedOnlyWhenTheImportTookAny()
    {
        // Act & Assert
        FileImportText.GroupEvents(new FileImportSummary { MemberEvents = 114 }).Should().Be("114 joins, leaves and renames");
        FileImportText.GroupEvents(new FileImportSummary { MemberEvents = 1 }).Should().Be("1 join, leave or rename");
        FileImportText.GroupEvents(new FileImportSummary()).Should().BeNull();
    }

    [Fact]
    public void Parts_OfAnExportOfSeveralFiles_NameWhatIsInWhatIsMissingAndWhatWasJoined()
    {
        // Arrange
        var guide = new MessengerConversationProviderInfo().ImportGuide;

        // Act
        var first = FileImportText.Parts(new FileImportSummary { Parts = [MessengerExportParts.Export] }, guide)!;
        var both = FileImportText.Parts(new FileImportSummary { Parts = [MessengerExportParts.Export, MessengerExportParts.SecureStorage], JoinedChats = 1 }, guide)!;
        var several = FileImportText.Parts(new FileImportSummary { Parts = [MessengerExportParts.Export, MessengerExportParts.SecureStorage], JoinedChats = 3 }, guide)!;

        // Assert
        first.Titles.Should().Equal("Chats before end-to-end encryption");
        first.Absent.Select(way => way.Part).Should().Equal(MessengerExportParts.SecureStorage);
        first.Note.Should().Be("End-to-end encrypted chats come in an archive of their own, not added yet.");
        both.Titles.Should().Equal("Chats before end-to-end encryption", "End-to-end encrypted chats");
        both.Absent.Should().BeEmpty();
        both.Note.Should().Be("1 chat is in both archives and is joined into one.");
        several.Note.Should().Be("3 chats are in both archives; each is joined into one.");
    }

    [Fact]
    public void LeftOut_NamesEachFileTheImportDidNotTake_WithWhyInTheGuidesWords()
    {
        // Arrange
        var guide = new WhatsAppConversationProviderInfo().ImportGuide;
        var summary = new FileImportSummary
        {
            LeftOut =
            [
                new FileImportLeftOut("notes.pdf", new FileImportRejectedException(FileImportRejection.WrongFileType, "Not a chat.")),
                new FileImportLeftOut("Alex (1).zip", new FileImportRejectedException(FileImportRejection.SameChatLater, "Repeated.")),
            ],
        };

        // Act & Assert
        FileImportText.LeftOut(summary, guide).Should().Equal(
            new FileImportLeftOutLine("notes.pdf", guide.WrongFileType),
            new FileImportLeftOutLine("Alex (1).zip", "A file chosen after it holds the same chat, and that one is taken."));
        FileImportText.LeftOut(summary, guide: null).Select(line => line.Reason).Should().Equal("Not a chat.", "Repeated.");
        FileImportText.LeftOut(new FileImportSummary(), guide).Should().BeEmpty();
    }

    [Fact]
    public void LeftOut_AFileWhoseNameAnotherChosenFileHas_IsNamedWithItsPlaceAmongThem()
    {
        // Arrange
        var summary = new FileImportSummary
        {
            LeftOut =
            [
                new FileImportLeftOut("Lena Moroz.zip", new FileImportRejectedException(FileImportRejection.SameChatLater, "Repeated."))
                {
                    Place = new ChosenFilePlace(1, 3),
                },
                new FileImportLeftOut("notes.pdf", new FileImportRejectedException(FileImportRejection.WrongFileType, "Not a chat.")),
            ],
        };

        // Act & Assert
        FileImportText.LeftOut(summary, guide: null).Select(line => line.FileName).Should().Equal("Lena Moroz.zip (file 1 of 3)", "notes.pdf");
    }

    [Fact]
    public void Parts_OfAnExportOfOneFile_AreNone()
    {
        // Act & Assert
        FileImportText.Parts(new FileImportSummary { PrivateChats = 3 }, new MessengerConversationProviderInfo().ImportGuide).Should().BeNull();
        FileImportText.Parts(new FileImportSummary { Parts = [1] }, new TelegramExportConversationProviderInfo().ImportGuide).Should().BeNull();
        FileImportText.Parts(new FileImportSummary { Parts = [1] }, guide: null).Should().BeNull();
    }

    [Fact]
    public void Skipped_NamesWhatWasPassedOver_OrNothing()
    {
        // Act & Assert
        FileImportText.Skipped(new FileImportSummary { Skipped = [Supergroups(9), LeftChats(61), UnknownChats(1)] })
            .Should().Be("9 supergroups, 61 chats you left and 1 chat of an unknown kind");
        FileImportText.Skipped(new FileImportSummary { Skipped = [LeftChats(1)] }).Should().Be("1 chat you left");
        FileImportText.Skipped(new FileImportSummary { Skipped = [Supergroups(0)] }).Should().BeNull();
        FileImportText.Skipped(new FileImportSummary { PrivateChats = 5 }).Should().BeNull();
    }

    [Fact]
    public void CutShort_NamesWhatWasKeptCutShort_WithItsReason_OrNothing()
    {
        // Arrange
        var cut = new FileImportSummary { CutShort = [new(19, "long message", null, "The export keeps the first 2 KB.")] };

        // Act & Assert
        FileImportText.CutShort(cut).Should().Be("19 long messages");
        FileImportText.CutShortReason(cut).Should().Be("The export keeps the first 2 KB.");
        FileImportText.CutShort(new FileImportSummary()).Should().BeNull();
    }

    [Fact]
    public void SkippedReason_ExplainsOnlyTheKindsThatWereSkipped()
    {
        // Act & Assert
        FileImportText.SkippedReason(new FileImportSummary { Skipped = [Supergroups(9), LeftChats(61)] })
            .Should().Be("Supergroups are too large. A chat you left keeps only your messages.");
        FileImportText.SkippedReason(new FileImportSummary { Skipped = [Supergroups(0), UnknownChats(2)] })
            .Should().Be("A chat of an unknown kind cannot be read.");
    }

    [Fact]
    public void KeptTwice_NamesTheGroup_AndSaysBothStay()
    {
        // Act & Assert
        FileImportText.KeptTwice(new FileImportSummary()).Should().BeNull();
        FileImportText.KeptTwice(new FileImportSummary { GroupsMaybeKeptTwice = ["Team"] }).Should().Be(
            "“Team” may be the same group as the “Team” added before: a group gets a new id when it is upgraded to a supergroup. Both are kept.");
    }

    private static FileImportSkip Supergroups(int count) => new(count, "supergroup", Plural: null, "Supergroups are too large.");

    private static FileImportSkip LeftChats(int count) => new(count, "chat you left", "chats you left", "A chat you left keeps only your messages.");

    private static FileImportSkip UnknownChats(int count) =>
        new(count, "chat of an unknown kind", "chats of an unknown kind", "A chat of an unknown kind cannot be read.");

    [Fact]
    public void Read_CountsMessagesAndChats()
    {
        // Act & Assert
        FileImportText.Read(new FileImportProgress(10, 100, Conversations: 2, Messages: 165_000, "Team"))
            .Should().Be("165,000 messages in 2 chats");
        FileImportText.Read(new FileImportProgress(10, 100, Conversations: 1, Messages: 1, null)).Should().Be("1 message in 1 chat");
    }

    [Theory]
    [InlineData(0, 200, 0)]
    [InlineData(199, 200, 99)]
    [InlineData(200, 200, 100)]
    [InlineData(260, 200, 100)]
    public void PercentRead_IsTheWholePercentOfTheFile(long read, long total, int expected)
    {
        // Act & Assert
        FileImportText.PercentRead(new FileImportProgress(read, total, 0, 0, null)).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    public void PercentRead_WithoutTheFilesLength_IsUnknown(long? total)
    {
        // Act & Assert
        FileImportText.PercentRead(new FileImportProgress(50, total, 0, 0, null)).Should().BeNull();
    }
}

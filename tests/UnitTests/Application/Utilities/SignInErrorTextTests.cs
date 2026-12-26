using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;

using System.Net.Sockets;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class SignInErrorTextTests
{
    private const string Provider = "Telegram";

    private const string RepackedArchive =
        "This archive cannot be read: it was packed again, compressed another way or protected with a password. Choose the archive as Instagram gave it.";

    private static readonly FileImportGuide Guide = new TelegramExportConversationProviderInfo().ImportGuide;

    [Theory]
    [InlineData(SignInRejection.InvalidPhone, "Telegram does not know this number. Check it and include the country code.")]
    [InlineData(SignInRejection.BannedPhone, "Telegram has blocked this number.")]
    [InlineData(SignInRejection.TooManyAttempts, "Too many attempts. Try again later.")]
    [InlineData(SignInRejection.CodeExpired, "This code has expired. Go back with “Use another number” to get a new one.")]
    [InlineData(SignInRejection.UnsupportedStep, "Telegram asks for a sign-in step this app does not support yet.")]
    [InlineData(SignInRejection.InvalidApiCredentials, "Telegram refuses the API ID of this sign-in. Go back and enter your own under “Advanced”, or check the one you entered.")]
    public void Describe_Rejection_NamesTheCause(SignInRejection reason, string expected)
    {
        // Act & Assert
        SignInErrorText.Describe(new SignInRejectedException(reason), Provider).Should().Be(expected);
    }

    [Fact]
    public void Describe_TooManyAttemptsWithAWait_SaysHowLong()
    {
        // Arrange
        var rejection = new SignInRejectedException(SignInRejection.TooManyAttempts) { RetryAfter = TimeSpan.FromSeconds(4_000) };

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider).Should().Be("Too many attempts. Try again in 1h 6m.");
    }

    [Fact]
    public void Describe_UnsupportedStepWithAName_NamesTheStep()
    {
        // Arrange
        var rejection = new SignInRejectedException(SignInRejection.UnsupportedStep) { Step = "email code" };

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider)
            .Should().Be("Telegram asks for a sign-in step this app does not support yet (email code).");
    }

    [Fact]
    public void Describe_WrongCodeOrPassword_BlamesTheInput()
    {
        // Act & Assert
        SignInErrorText.Describe(new InvalidVerificationCodeException(), Provider).Should().Be("Incorrect verification code. Try again.");
        SignInErrorText.Describe(new InvalidPasswordException(), Provider).Should().Be("Incorrect password. Try again.");
    }

    [Fact]
    public void Describe_NetworkFault_BlamesTheConnection()
    {
        // Arrange
        var exception = new InvalidOperationException("Login failed", new SocketException((int)SocketError.TimedOut));

        // Act & Assert
        SignInErrorText.Describe(exception, Provider).Should().Be("Connection failed. Check your internet connection and try again.");
    }

    [Fact]
    public void Describe_AFailureOfTheDiskWhileAFileIsImported_DoesNotBlameTheConnection()
    {
        // Act & Assert
        SignInErrorText.Describe(new IOException("The rows could not be saved."), Provider, Guide).Should().BeNull();
    }

    [Theory]
    [InlineData(FileImportRejection.WrongFileType,
        "This file is not JSON. In the export window of Telegram Desktop set the format to “Machine-readable JSON”, export again and choose the new result.json.")]
    [InlineData(FileImportRejection.UnknownContent,
        "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.")]
    [InlineData(FileImportRejection.Damaged,
        "The export is cut off or damaged. Make the export again and choose the new result.json.")]
    [InlineData(FileImportRejection.NothingToImport,
        "The export holds no chats. Tick personal chats, private groups or channels in the export window and export again.")]
    [InlineData(FileImportRejection.AnotherAccount,
        "This export is of another account. To see it, sign in with it as another account.")]
    public void Describe_FileRejection_SaysWhatToDoWithTheExport(FileImportRejection reason, string expected)
    {
        // Act & Assert
        SignInErrorText.Describe(new FileImportRejectedException(reason, "technical"), Provider, Guide).Should().Be(expected);
    }

    [Theory]
    [InlineData(FileImportRejection.OtherExportFormat,
        "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.")]
    [InlineData(FileImportRejection.UnreadableDates,
        "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.")]
    [InlineData(FileImportRejection.OtherLanguage,
        "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.")]
    [InlineData(FileImportRejection.OtherMessenger,
        "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.")]
    [InlineData(FileImportRejection.Unpacked,
        "This file is not a Telegram export. Choose the result.json that Telegram Desktop wrote into its export folder.")]
    [InlineData(FileImportRejection.Repacked,
        "The export is cut off or damaged. Make the export again and choose the new result.json.")]
    public void Describe_RejectionTheGuideHasNoSentenceFor_FallsBackOnTheNearestOne(FileImportRejection reason, string expected)
    {
        // Arrange
        var guide = Guide with { OtherExportFormat = null };

        // Act & Assert
        SignInErrorText.Describe(new FileImportRejectedException(reason, "technical"), Provider, guide).Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(InstagramArchiveRejections))]
    public void Describe_ArchiveTurnedDown_SaysWhatToDoAboutIt(Exception rejection, string expected)
    {
        // Act & Assert
        SignInErrorText.Describe(rejection, InstagramConversationProviderInfo.Name, new InstagramConversationProviderInfo().ImportGuide).Should().Be(expected);
    }

    public static TheoryData<Exception, string> InstagramArchiveRejections => new()
    {
        { new ZipFormatException(ZipFormatProblem.NotZip), "This file is not a ZIP archive. Choose the archive Instagram gave you, without unpacking it." },
        { new ZipFormatException(ZipFormatProblem.Truncated), "The export is cut off or damaged. Download the archive again or make a new export." },
        { new ZipFormatException(ZipFormatProblem.SizeAfterData), RepackedArchive },
        { new ZipFormatException(ZipFormatProblem.Encrypted), RepackedArchive },
        { new MetaExportFormatException(MetaExportFormatProblem.ChatSplitApart, "pat_1"), RepackedArchive },
        { new MetaExportFormatException(MetaExportFormatProblem.Damaged, "pat_1"), "The export is cut off or damaged. Download the archive again or make a new export." },
        { new MetaExportFormatException(MetaExportFormatProblem.HtmlExport), "This export is in HTML. Make it again with the format set to JSON and choose the new archive." },
        { new MetaExportFormatException(MetaExportFormatProblem.NoChats), "This archive holds no Instagram chats. Make the export again with Messages selected and choose the new archive." },
        {
            new MetaExportFormatException(MetaExportFormatProblem.OtherMessenger),
            "This is an export of a Facebook account. To import its Messenger chats, choose Facebook Messenger on the sign-in page."
        },
        {
            NothingToImport(InstagramSummaryWording.Of(new ExportSummary { SkippedMessageRequests = 2, SkippedLargeGroups = 1 })),
            "The export holds no chats this app analyzes, only 2 message requests and 1 group over 100 members. Make the export again with Messages selected."
        },
    };

    [Theory]
    [MemberData(nameof(MessengerArchiveRejections))]
    public void Describe_MessengerArchiveTurnedDown_SaysWhatToDoAboutIt(Exception rejection, string expected)
    {
        // Act & Assert
        SignInErrorText.Describe(rejection, MessengerConversationProviderInfo.Name, new MessengerConversationProviderInfo().ImportGuide).Should().Be(expected);
    }

    public static TheoryData<Exception, string> MessengerArchiveRejections => new()
    {
        { new ZipFormatException(ZipFormatProblem.NotZip), "This file is not a ZIP archive. Choose the archive as you downloaded it, without unpacking it." },
        { new ZipFormatException(ZipFormatProblem.Truncated), "The export is cut off or damaged. Download the archive again." },
        {
            new ZipFormatException(ZipFormatProblem.Encrypted),
            "This archive cannot be read: it was packed again, compressed another way or protected with a password. Choose the archive as you downloaded it."
        },
        { new MetaExportFormatException(MetaExportFormatProblem.Damaged), "The export is cut off or damaged. Download the archive again." },
        { new MetaExportFormatException(MetaExportFormatProblem.HtmlExport), "This export is in HTML. Make it again with the format set to JSON and choose the new archive." },
        {
            new MetaExportFormatException(MetaExportFormatProblem.NoChats),
            "This archive holds no Messenger chats. Choose the export of your Facebook information made with Messages selected, or the download of your encrypted chats."
        },
        {
            new MetaExportFormatException(MetaExportFormatProblem.OtherMessenger),
            "This is an export of an Instagram account. To import it, choose Instagram on the sign-in page."
        },
        {
            AnotherAccount("Sam Stranger"),
            "This export is of another account, Sam Stranger. To see it, sign in with it as another account."
        },
    };

    [Theory]
    [MemberData(nameof(SignalFileRejections))]
    public void Describe_SignalFileTurnedDown_SaysWhatToDoAboutIt(Exception rejection, string expected)
    {
        // Act & Assert
        SignInErrorText.Describe(rejection, SignalConversationProviderInfo.Name, new SignalConversationProviderInfo().ImportGuide).Should().Be(expected);
    }

    public static TheoryData<Exception, string> SignalFileRejections => new()
    {
        { new SignalFormatException(SignalFormatProblem.NotJsonLines), "Choose the file main.jsonl from the folder of the export." },
        {
            new SignalFormatException(SignalFormatProblem.NotSignalExport),
            "This is not the main.jsonl of a Signal export. Choose the file main.jsonl from the folder Export chat history made."
        },
        {
            new SignalFormatException(SignalFormatProblem.NotText),
            "This looks like a Signal backup, which is encrypted. In Signal use Export chat history instead and choose the main.jsonl it makes."
        },
        { new SignalFormatException(SignalFormatProblem.Damaged), "The export is cut off or damaged. Export the chat history again." },
        {
            new SignalFormatException(SignalFormatProblem.Damaged) { ConversationName = "Alex Brook" },
            "The export is cut off or damaged in the chat “Alex Brook”. Export the chat history again."
        },
        {
            NothingToImport(SignalSummaryWording.Of(new ExportSummary { SkippedServiceChats = 1, SkippedLargeGroups = 2 })),
            "The export holds no chats this app analyzes, only 1 Signal's own release notes chat and 2 groups over 100 members. "
            + "Chats with people and groups of up to 100 members are analyzed."
        },
        {
            AnotherAccount("Sam Stranger"),
            "This export is of another account, Sam Stranger. To see it, sign in with it as another account."
        },
    };

    [Theory]
    [MemberData(nameof(WhatsAppFileRejections))]
    public void Describe_WhatsAppFileTurnedDown_SaysWhatToDoAboutIt(Exception rejection, string expected)
    {
        // Act & Assert
        SignInErrorText.Describe(rejection, WhatsAppConversationProviderInfo.Name, new WhatsAppConversationProviderInfo().ImportGuide).Should().Be(expected);
    }

    public static TheoryData<Exception, string> WhatsAppFileRejections => new()
    {
        {
            new WhatsAppFormatException(WhatsAppFormatProblem.NotText),
            "This is not a file of a chat export. In WhatsApp open the chat, use Export chat and choose the .zip or .txt file it makes."
        },
        {
            new WhatsAppFormatException(WhatsAppFormatProblem.NotWhatsAppExport),
            "This is not a WhatsApp chat export: no line at its start begins with a date. In WhatsApp open the chat and use Export chat."
        },
        {
            new WhatsAppFormatException(WhatsAppFormatProblem.TimeBeforeDate),
            "The file writes the time before the date, which the app cannot read. Set WhatsApp to English and export the chat again."
        },
        {
            new WhatsAppFormatException(WhatsAppFormatProblem.OtherMessenger, "It is of Signal."),
            "This is an export of another messenger. To import it, choose that messenger on the sign-in page."
        },
        {
            new WhatsAppFormatException(WhatsAppFormatProblem.UnreadableDates),
            "The app cannot read this file: most of its messages carry a date or a time that does not exist. "
            + "Export the chat again and choose the file as WhatsApp made it."
        },
        {
            new WhatsAppFormatException(WhatsAppFormatProblem.OtherCalendar),
            "The app cannot read the dates in this file. If the phone shows years of another calendar, such as the Buddhist one, "
            + "set it to the Gregorian calendar and export the chat again."
        },
        { new ZipFormatException(ZipFormatProblem.Truncated, "chat.txt"), "The export is cut off or damaged. Export the chat again." },
        {
            new ZipFormatException(ZipFormatProblem.Encrypted, "chat.txt"),
            "This archive cannot be read: it was packed again, compressed another way or protected with a password. Choose the archive as WhatsApp made it."
        },
        {
            NothingToImport(WhatsAppSummaryWording.Of(new ExportSummary { IsSingleChat = true, EmptyChats = 1 })),
            "This chat holds no message to analyze: only lines WhatsApp wrote itself and deleted messages. Choose the export of another chat."
        },
        {
            NothingToImport(WhatsAppSummaryWording.Of(new ExportSummary { IsSingleChat = true, SkippedLargeGroups = 1 })),
            "This chat is a group of more than 100 members, larger than the groups this app analyzes. Choose the export of another chat."
        },
        {
            AnotherAccount("Sam"),
            "This export is of another account, Sam. To see it, sign in with it as another account."
        },
    };

    [Fact]
    public void Describe_DamagedFile_NamesTheChatItBrokeOffIn()
    {
        // Arrange
        var rejection = new FileImportRejectedException(FileImportRejection.Damaged, "technical") { ConversationName = "Pat Partner" };

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider, Guide).Should().Be(
            "The export is cut off or damaged in the chat “Pat Partner”. Make the export again and choose the new result.json.");
    }

    [Fact]
    public void Describe_NothingToImport_ListsWhatWasPassedOver()
    {
        // Arrange
        var rejection = NothingToImport(TelegramExportSummaryWording.Of(new ExportSummary { SkippedOwnMessagesGroups = 9, SkippedLeftChats = 61 }));

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider, Guide).Should().Be(
            "The export holds no chats this app analyzes, only 9 supergroups with only your messages and 61 chats you left. "
            + "Tick personal chats, private groups or channels in the export window and export again.");
    }

    [Fact]
    public void Describe_NothingToImport_NamesTheChatsWithNoMessages()
    {
        // Arrange
        var rejection = NothingToImport(TelegramExportSummaryWording.Of(new ExportSummary { EmptyChats = 2 }));

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider, Guide).Should().Be(
            "The export holds no chats this app analyzes, only 2 chats with no messages. "
            + "Tick personal chats, private groups or channels in the export window and export again.");
    }

    [Theory]
    [InlineData(1, 0, 0, "This chat is a group of more than 100 members, larger than the groups this app analyzes. Export a personal chat, a private group or a channel.")]
    [InlineData(0, 1, 0, "This chat is of a kind the app does not know. Export a personal chat, a private group or a channel.")]
    [InlineData(0, 0, 1, "This chat holds no message to analyze: only lines of the service, such as a pin or a new photo. "
        + "Export a personal chat, a private group or a channel.")]
    public void Describe_NothingToImportInOneChatsExport_SaysWhatTheChatIs(int largeGroups, int unknown, int empty, string expected)
    {
        // Arrange
        var rejection = NothingToImport(TelegramExportSummaryWording.Of(new ExportSummary
        {
            IsSingleChat = true,
            SkippedLargeGroups = largeGroups,
            SkippedUnknownChats = unknown,
            EmptyChats = empty,
        }));

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider, Guide).Should().Be(expected);
    }

    [Fact]
    public void Describe_AnotherAccount_NamesWhoseTheExportIs()
    {
        // Arrange
        var rejection = new FileImportRejectedException(FileImportRejection.AnotherAccount, "technical") { AccountName = "Sam Stranger" };

        // Act & Assert
        SignInErrorText.Describe(rejection, Provider, Guide).Should().Be(
            "This export is of another account, Sam Stranger. To see it, sign in with it as another account.");
    }

    [Fact]
    public void Describe_AFileWhoseChatALaterChosenFileHolds_SaysTheLaterOneIsTaken()
    {
        // Act & Assert
        SignInErrorText.Describe(new FileImportRejectedException(FileImportRejection.SameChatLater, "technical"), Provider, Guide)
            .Should().Be("A file chosen after it holds the same chat, and that one is taken.");
    }

    [Fact]
    public void Describe_NoneOfTheChosenFilesTaken_SaysWhyForEachFile()
    {
        // Arrange
        var guide = new WhatsAppConversationProviderInfo().ImportGuide;
        var none = new NoFileTakenException(
        [
            new FileImportLeftOut("notes.pdf", new FileImportRejectedException(FileImportRejection.WrongFileType, "technical")),
            new FileImportLeftOut("Alex.zip", new FileImportRejectedException(FileImportRejection.UnknownContent, "technical")),
        ]);

        // Act & Assert
        SignInErrorText.Describe(none, Provider, guide).Should().Be(
            $"None of the 2 files can be imported. notes.pdf: {guide.WrongFileType} Alex.zip: {guide.UnknownContent}");
        SignInErrorText.Describe(none, Provider).Should().BeNull();
    }

    [Fact]
    public void Describe_NoneOfTheChosenFilesTaken_PlacesAFileWhoseNameAnotherHas()
    {
        // Arrange
        var guide = new WhatsAppConversationProviderInfo().ImportGuide;
        var none = new NoFileTakenException(
        [
            new FileImportLeftOut("Alex.zip", new FileImportRejectedException(FileImportRejection.UnknownContent, "technical"))
            {
                Place = new ChosenFilePlace(1, 2),
            },
            new FileImportLeftOut("Alex.zip", new FileImportRejectedException(FileImportRejection.UnknownContent, "technical"))
            {
                Place = new ChosenFilePlace(2, 2),
            },
        ]);

        // Act & Assert
        SignInErrorText.Describe(none, Provider, guide).Should().Be(
            $"None of the 2 files can be imported. Alex.zip (file 1 of 2): {guide.UnknownContent} Alex.zip (file 2 of 2): {guide.UnknownContent}");
    }

    [Fact]
    public void Describe_FileRejectionOfAProviderWithoutAGuide_IsNotWorded()
    {
        // Act & Assert
        SignInErrorText.Describe(new FileImportRejectedException(FileImportRejection.WrongFileType, "technical"), Provider)
            .Should().BeNull();
    }

    private static FileImportRejectedException NothingToImport(FileImportSummary contents) =>
        new(FileImportRejection.NothingToImport, "technical") { Contents = contents };

    private static FileImportRejectedException AnotherAccount(string accountName) =>
        new(FileImportRejection.AnotherAccount, "technical") { AccountName = accountName };

    [Fact]
    public void Describe_UnknownFailure_IsNotWorded()
    {
        // Act & Assert
        SignInErrorText.Describe(new InvalidOperationException("boom"), Provider).Should().BeNull();
    }
}

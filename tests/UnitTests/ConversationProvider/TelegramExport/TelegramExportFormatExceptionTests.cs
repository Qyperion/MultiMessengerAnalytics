using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportFormatExceptionTests
{
    [Theory]
    [InlineData(TelegramExportFormatProblem.NotJson, FileImportRejection.WrongFileType)]
    [InlineData(TelegramExportFormatProblem.NotTelegramExport, FileImportRejection.UnknownContent)]
    [InlineData(TelegramExportFormatProblem.WithoutExactTimes, FileImportRejection.OtherExportFormat)]
    [InlineData(TelegramExportFormatProblem.Damaged, FileImportRejection.Damaged)]
    public void EveryProblem_ReachesTheSignInPageAsAFileRejection(TelegramExportFormatProblem problem, FileImportRejection expected)
    {
        // Act
        FileImportRejectedException rejection = new TelegramExportFormatException(problem);

        // Assert
        rejection.Reason.Should().Be(expected);
    }

    [Fact]
    public void ADamagedFile_NamesTheChatItBrokeOffIn()
    {
        // Act
        FileImportRejectedException rejection = new TelegramExportFormatException(TelegramExportFormatProblem.Damaged, "Pat Partner");

        // Assert
        rejection.ConversationName.Should().Be("Pat Partner");
        rejection.Contents.Should().BeNull();
    }
}

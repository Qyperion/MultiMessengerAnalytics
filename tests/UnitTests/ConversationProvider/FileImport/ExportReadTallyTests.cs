using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportReadTallyTests
{
    private static readonly DateTime Earlier = new(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = new(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);

    private readonly List<ExportReadProgress> _reports = [];
    private long _bytesRead;

    [Fact]
    public void Summarize_CountsEachShapeOfChat_AndTheChatWithSelfOnce()
    {
        var tally = NewTally();
        foreach (var shape in new[]
                 {
                     ExportChatShape.WithOnePerson, ExportChatShape.WithOnePerson, ExportChatShape.WithBot, ExportChatShape.WithSelf,
                     ExportChatShape.WithSelf, ExportChatShape.Group, ExportChatShape.Channel,
                 })
            tally.Count(shape);

        var summary = tally.Summarize(new ExportSummary { SkippedLargeGroups = 3 });

        summary.Should().BeEquivalentTo(
            new { PrivateChats = 2, BotChats = 1, HasSavedMessages = true, Groups = 1, Channels = 1, Conversations = 6, SkippedLargeGroups = 3 },
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public void Summarize_TakesTheRowsHandedOver_AndTheLatestLastMessage()
    {
        var tally = NewTally();
        tally.Begin(ExportChatShape.Group, "Team");
        tally.Message();
        tally.Message();
        tally.End(Later);
        tally.NoteLastMessage(Earlier);
        tally.NoteLastMessage(null);

        tally.Summarize(new ExportSummary()).Should().BeEquivalentTo(
            new { Messages = 2L, LatestMessageDate = (DateTime?)Later }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public void BeginAndEnd_Report_TheChatBeingReadThenNone()
    {
        var tally = NewTally();
        _bytesRead = 10;
        tally.Begin(ExportChatShape.WithOnePerson, "Pat");
        _bytesRead = 20;
        tally.Message();
        tally.End(Later);

        _reports.Should().Equal(new ExportReadProgress(10, 1, 0, "Pat"), new ExportReadProgress(20, 1, 1, null));
    }

    [Fact]
    public void Message_ReportsAtEveryMessagesPerReportRows()
    {
        var tally = NewTally();
        for (var row = 0; row < (2 * ExportReadProgress.MessagesPerReport) + 1; row++)
            tally.Message();

        _reports.Select(report => report.Messages).Should().Equal(ExportReadProgress.MessagesPerReport, 2L * ExportReadProgress.MessagesPerReport);
    }

    [Fact]
    public void ReportIfFarRead_Reports_OnceBytesPerReportMoreAreReadSinceTheLastReport()
    {
        var tally = NewTally();
        _bytesRead = ExportReadProgress.BytesPerReport - 1;
        tally.ReportIfFarRead();
        _bytesRead = ExportReadProgress.BytesPerReport;
        tally.ReportIfFarRead();
        _bytesRead = (2 * ExportReadProgress.BytesPerReport) - 1;
        tally.ReportIfFarRead();

        _reports.Select(report => report.BytesRead).Should().Equal(ExportReadProgress.BytesPerReport);
    }

    private ExportReadTally NewTally() => new(new SynchronousProgress<ExportReadProgress>(_reports.Add), () => _bytesRead);
}

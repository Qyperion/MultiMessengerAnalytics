using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportContentStampTests
{
    [Fact]
    public void OfStamps_TheSameStamps_GiveTheSameStamp_AndAnotherOrderAnother()
    {
        // Act
        var stamp = ExportContentStamp.OfStamps(["a1", "b2"]);

        // Assert
        stamp.Should().HaveLength(32).And.Be(ExportContentStamp.OfStamps(["a1", "b2"]));
        ExportContentStamp.OfStamps(["b2", "a1"]).Should().NotBe(stamp);
    }

    [Fact]
    public void OfStamps_TellsWhereOneStampEndsAndTheNextBegins()
    {
        ExportContentStamp.OfStamps(["ab", "c"]).Should().NotBe(ExportContentStamp.OfStamps(["a", "bc"]));
    }

    [Fact]
    public void OfStamps_OneWithoutAStamp_GivesNone()
    {
        ExportContentStamp.OfStamps(["a1", null]).Should().BeNull();
    }
}

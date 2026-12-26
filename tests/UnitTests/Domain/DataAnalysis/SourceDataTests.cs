using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis;

public class SourceDataTests
{
    private static readonly DateTime FirstPostAt = new(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc);

    private static readonly IReadOnlyList<SourceData> Kinds =
        [.. Enum.GetValues<SourceData>().Where(kind => kind is not (SourceData.None or SourceData.All))];

    [Fact]
    public void All_IsEveryKind_AndEachKindHasItsOwnBit()
    {
        // Act & Assert
        Kinds.Should().OnlyContain(kind => int.IsPow2((int)kind)).And.OnlyHaveUniqueItems();
        Kinds.Aggregate((all, one) => all | one).Should().Be(SourceData.All);
    }

    [Fact]
    public void UnlessToldOtherwise_AnAnalysisKnowsEverything()
    {
        // Arrange
        var dialog = Analyses.Private();
        var channel = new ChannelAnalysisResult("chan1", "Dev News", [Post("1", FirstPostAt, text: "first")], new StatisticsConfiguration());
        var global = new GlobalAnalysisResult([]);

        // Act & Assert
        new StatisticsConfiguration().KnownData.Should().Be(SourceData.All);
        dialog.Tells(SourceData.All).Should().BeTrue();
        channel.Tells(SourceData.All).Should().BeTrue();
        global.Tells(SourceData.All).Should().BeTrue();
    }

    [Fact]
    public void AnAnalysis_TellsOnlyWhatItsSourceDoes()
    {
        // Arrange
        var source = Analyses.Private();
        var configuration = new StatisticsConfiguration { KnownData = SourceData.ReplyLinks | SourceData.Edits };

        // Act
        var dialog = new DialogAnalysisResult("p", "Private", source.Messages, source.Users, configuration, DialogKind.Private);
        var channel = new ChannelAnalysisResult("chan1", "Dev News", [Post("1", FirstPostAt, text: "first")], configuration);
        var global = new GlobalAnalysisResult([], knownData: SourceData.ReplyLinks | SourceData.Edits);

        // Assert
        dialog.Tells(SourceData.ReplyLinks).Should().BeTrue();
        dialog.Tells(SourceData.Albums).Should().BeFalse();
        dialog.Tells(SourceData.ReplyLinks | SourceData.Albums).Should().BeFalse("every kind asked about has to be known");
        channel.Tells(SourceData.Edits).Should().BeTrue();
        channel.Tells(SourceData.PostCounters).Should().BeFalse();
        global.Tells(SourceData.Edits).Should().BeTrue();
        global.Tells(SourceData.CallKinds).Should().BeFalse();
    }

    [Theory]
    [InlineData(SourceData.All, 0)]
    [InlineData(SourceData.All & ~SourceData.TextEntities, 1)]
    public void LinksAndHashtagsBesideAMention_AreReadFromTheText_OnlyWhereTheSourceDoesNotMarkThem(SourceData knownData, int expected)
    {
        // Arrange
        var source = Analyses.Private();
        var author = source.Users[0];
        var mentioned = source.Users[1];
        var text = "@" + mentioned.FullName + " see example.com #trip";
        var message = new Message
        {
            MessageId = "mention-1",
            FromId = author.Id,
            Date = FirstPostAt,
            Text = text,
            Entities = [new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = mentioned.FullName.Length + 1, UserId = mentioned.Id }],
        };
        var configuration = new StatisticsConfiguration { KnownData = knownData };

        // Act
        var dialog = new DialogAnalysisResult("p", "Private", [message], source.Users, configuration, DialogKind.Private);

        // Assert
        dialog.WholeDialogStatistics.MediaStatistics.LinksCount.Should().Be(expected);
        dialog.WholeDialogStatistics.WordsStatistics.TotalHashtagOccurrences.Should().Be(expected);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public class MostReactedMediaStatisticsTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 10, 0, 0);

    [Fact]
    public void Top_ListsEveryMediaTypeTogetherBestFirst()
    {
        // Arrange
        Message[] messages =
        [
            Media("1", MediaType.Photo, 2, 0),
            Media("2", MediaType.VoiceMsg, 5, 1),
            Media("3", MediaType.Video, 3, 2),
        ];

        // Act
        var statistics = new MostReactedMediaStatistics(messages, MediaTypeSet.Attachments);

        // Assert
        statistics.Top.Select(reacted => reacted.Message.MessageId).Should().Equal("2", "3", "1");
        statistics.Top.Select(reacted => reacted.Reactions).Should().Equal(5, 3, 2);
    }

    [Fact]
    public void Top_LeavesOutMediaWithASingleReaction()
    {
        // Arrange
        Message[] messages = [Media("1", MediaType.Photo, 1, 0), Media("2", MediaType.Photo, 1, 1), Media("3", MediaType.Gif, 2, 2)];

        // Act
        var statistics = new MostReactedMediaStatistics(messages, MediaTypeSet.Attachments);

        // Assert
        statistics.Top.Should().ContainSingle().Which.Message.MessageId.Should().Be("3");
        statistics.Reacted.Should().Be(3);
        statistics.Eligible.Should().Be(1);
    }

    [Fact]
    public void Top_IsEmptyWhenNoMediaReachesTheFloor()
    {
        // Act
        var statistics = new MostReactedMediaStatistics([Media("1", MediaType.Photo, 1, 0)], MediaTypeSet.Attachments);

        // Assert
        statistics.Top.Should().BeEmpty();
        statistics.Reacted.Should().Be(1);
    }

    [Fact]
    public void Top_BreaksATieByTheEarlierMessage()
    {
        // Arrange
        Message[] messages = [Media("late", MediaType.Photo, 4, 5), Media("early", MediaType.Video, 4, 1)];

        // Act
        var statistics = new MostReactedMediaStatistics(messages, MediaTypeSet.Attachments);

        // Assert
        statistics.Top.Select(reacted => reacted.Message.MessageId).Should().Equal("early", "late");
    }

    [Fact]
    public void Top_KeepsTheConfiguredNumber()
    {
        // Arrange
        var messages = Enumerable.Range(0, StatisticsConstants.Reactions.MostReactedMediaCount + 3)
            .Select(index => Media($"m{index}", MediaType.Photo, 2 + index, index))
            .ToList();

        // Act
        var statistics = new MostReactedMediaStatistics(messages, MediaTypeSet.Attachments);

        // Assert
        statistics.Top.Should().HaveCount(StatisticsConstants.Reactions.MostReactedMediaCount);
        statistics.Eligible.Should().Be(messages.Count);
    }

    [Fact]
    public void Top_SkipsTypesOutsideTheListAndTheSource()
    {
        // Arrange
        Message[] messages =
        [
            Media("sticker", MediaType.Sticker, 9, 0),
            Media("gif", MediaType.Gif, 7, 1),
            Media("photo", MediaType.Photo, 3, 2),
        ];

        // Act
        var statistics = new MostReactedMediaStatistics(messages, MediaTypeSet.Of([MediaType.Photo, MediaType.Video]));

        // Assert
        statistics.Top.Select(reacted => reacted.Message.MessageId).Should().Equal("photo");
        statistics.Reacted.Should().Be(1);
    }

    private static Message Media(string id, MediaType type, int reactions, int minutes) => new()
    {
        MessageId = id,
        FromId = "u1",
        Date = Start.AddMinutes(minutes),
        Media = new() { Type = type },
        Reactions = [new Reaction { Emoji = "👍", Count = reactions }],
    };
}

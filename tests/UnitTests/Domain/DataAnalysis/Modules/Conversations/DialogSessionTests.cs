using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class DialogSessionTests
{
    private static readonly DateTime Start = new(2024, 3, 4, 10, 0, 0);

    [Fact]
    public void Answers_PairEveryChangeOfAuthor_WithTheMessageBeforeIt()
    {
        // Arrange
        var session = Session(("1", "a", 0), ("2", "a", 1), ("3", "b", 3), ("4", "a", 4));

        // Act
        var answers = session.Answers().Select(pair => (pair.Previous.MessageId, pair.Answer.MessageId)).ToList();

        // Assert
        answers.Should().Equal(("2", "3"), ("3", "4"));
    }

    [Fact]
    public void Answers_SkipAMessageDatedBeforeTheOneItFollows()
    {
        // Arrange
        var session = Session(("1", "a", 5), ("2", "b", 2), ("3", "a", 6));

        // Act
        var answers = session.Answers().Select(pair => pair.Answer.MessageId).ToList();

        // Assert
        answers.Should().Equal("3");
    }

    private static DialogSession Session(params (string Id, string From, int Minute)[] messages) => new()
    {
        Messages = [.. messages.Select(message => TestMessages.Text(message.Id, message.From, Start.AddMinutes(message.Minute)))],
    };
}

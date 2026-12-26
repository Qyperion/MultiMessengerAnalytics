using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Mapping;

public class MetaChatMessagesTests
{
    private const long Millisecond = 1_700_000_000_000;

    [Fact]
    public void NextIdAt_MessagesOfTheSameMillisecond_TakeTheirPlaceAmongThem()
    {
        // Arrange
        var messages = new MetaChatMessages(capacity: 4);

        // Act
        string[] ids = [messages.NextIdAt(Millisecond), messages.NextIdAt(Millisecond), messages.NextIdAt(Millisecond + 1), messages.NextIdAt(Millisecond + 1)];

        // Assert
        ids.Should().Equal("1700000000000000", "1700000000000001", "1700000000001000", "1700000000001001");
    }

    [Fact]
    public void Add_CountsAMessageForItsAuthor_AnEventForNoOne()
    {
        // Arrange
        var messages = new MetaChatMessages(capacity: 3);

        // Act
        messages.Add(MessageOf("1", messages.NextIdAt(Millisecond)));
        messages.AddEvent(ExportMessages.Event(messages.NextIdAt(Millisecond + 1), MetaMessages.DateOf(Millisecond + 1), new DtoServiceAction()));
        messages.Add(MessageOf("1", messages.NextIdAt(Millisecond + 2)));

        // Assert
        messages.Messages.Should().HaveCount(3);
        messages.ByParticipant.Should().Equal(new Dictionary<string, int> { ["1"] = 2 });
    }

    private static DtoMessage MessageOf(string fromId, string messageId) =>
        MetaMessages.Message(messageId, fromId, Millisecond, "hi", new DtoMedia(), new DtoCall(), []);
}

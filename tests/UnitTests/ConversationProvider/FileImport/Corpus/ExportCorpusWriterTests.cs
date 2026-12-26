using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportCorpusWriterTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static readonly DtoChatRoster Roster = new() { Users = [new DtoUser { Id = "7", FirstName = "Pat", UserName = string.Empty }], Participants = [] };

    private static async IAsyncEnumerable<DtoMessage> MessagesAsync(int count)
    {
        for (var id = 1; id <= count; id++)
        {
            await Task.Yield();
            yield return new DtoMessage { MessageId = id.ToString(CultureInfo.InvariantCulture), FromId = "7", Text = "hi" };
        }
    }

    [Fact]
    public async Task WriteChatAsync_PagesTheMessagesOldestFirst_AndSavesAGroupsRoster()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var writer = new ExportCorpusWriter(cache, "token");

        // Act
        await writer.WriteChatAsync(ConversationKind.Group, "team", MessagesAsync(ExportCorpusKeys.MessagesPerPage + 1), Roster, Cancellation);

        // Assert
        cache.Data.Keys.Should().BeEquivalentTo(
            ExportCorpusKeys.Page("token", ConversationKind.Group, "team", 0),
            ExportCorpusKeys.Page("token", ConversationKind.Group, "team", 1),
            ExportCorpusKeys.Roster("token", "team"));
        var store = new ExportCorpusStore(cache);
        var key = new ExportCorpusChatKey(ConversationKind.Group, "team", "token");
        (await store.ReadRequiredPageAsync(key, 1, Cancellation)).Should().ContainSingle().Which.MessageId.Should().Be("101");
    }

    [Fact]
    public async Task WriteChatAsync_OfAChatWithOnePerson_SavesNoRoster()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        await new ExportCorpusWriter(cache, "token").WriteChatAsync(ConversationKind.Private, "7", MessagesAsync(2), Roster, Cancellation);

        // Assert
        cache.Data.Keys.Should().Equal(ExportCorpusKeys.Page("token", ConversationKind.Private, "7", 0));
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport.Mapping;

public class TelegramExportEditRuleTests
{
    private const string Edited = "2024-01-01T12:00:00";

    private static readonly List<DtoReaction> OneReaction = [new DtoReaction { Emoji = "👍", Count = 1 }];

    [Fact]
    public void IsEdit_MessageWithoutReactions_IsAnEdit()
    {
        TelegramExportEditRule.IsEdit(isForwarded: false, hasBotButtons: false, Edited, TelegramExportReactionSet.None).Should().BeTrue();
    }

    [Fact]
    public void IsEdit_NeverEdited_IsNot()
    {
        TelegramExportEditRule.IsEdit(isForwarded: false, hasBotButtons: false, editedLocalTime: null, TelegramExportReactionSet.None).Should().BeFalse();
    }

    [Fact]
    public void IsEdit_ForwardedMessage_IsNot()
    {
        TelegramExportEditRule.IsEdit(isForwarded: true, hasBotButtons: false, Edited, TelegramExportReactionSet.None).Should().BeFalse();
    }

    [Fact]
    public void IsEdit_BotMessageWithButtons_IsNot()
    {
        TelegramExportEditRule.IsEdit(isForwarded: false, hasBotButtons: true, Edited, TelegramExportReactionSet.None).Should().BeFalse();
    }

    [Theory]
    [InlineData("2024-01-01T12:00:00", false)]
    [InlineData("2024-01-01T12:00:01", false)]
    [InlineData("2024-01-01T11:59:59", true)]
    public void IsEdit_EveryReactorListed_IsAnEditOnlyWhenLaterThanTheLastReaction(string latestReaction, bool expected)
    {
        // Arrange
        var reactions = new TelegramExportReactionSet(OneReaction, IsEveryReactorListed: true, latestReaction);

        // Act
        var isEdit = TelegramExportEditRule.IsEdit(isForwarded: false, hasBotButtons: false, Edited, reactions);

        // Assert
        isEdit.Should().Be(expected);
    }

    [Theory]
    [InlineData("2024-01-01T11:00:00")]
    [InlineData(null)]
    public void IsEdit_SomeReactorsUnlisted_IsNot(string? latestReaction)
    {
        // Arrange
        var reactions = new TelegramExportReactionSet(OneReaction, IsEveryReactorListed: false, latestReaction);

        // Act
        var isEdit = TelegramExportEditRule.IsEdit(isForwarded: false, hasBotButtons: false, Edited, reactions);

        // Assert
        isEdit.Should().BeFalse();
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("\"forwarded_from\": \"Fay Source\"", false)]
    [InlineData("\"reactions\": [ { \"type\": \"emoji\", \"count\": 1, \"emoji\": \"👍\", \"recent\": [ { \"from_id\": \"user2\", \"date\": \"2024-01-01T12:00:00\" } ] } ]", false)]
    [InlineData("\"reactions\": [ { \"type\": \"emoji\", \"count\": 1, \"emoji\": \"👍\", \"recent\": [ { \"from_id\": \"user2\", \"date\": \"2024-01-01T09:00:00\" } ] } ]", true)]
    [InlineData("\"reactions\": [ { \"type\": \"emoji\", \"count\": 2, \"emoji\": \"👍\", \"recent\": [ { \"from_id\": \"user2\", \"date\": \"2024-01-01T09:00:00\" } ] } ]", false)]
    [InlineData("\"reactions\": [ { \"type\": \"emoji\", \"count\": 236, \"emoji\": \"👍\" } ]", false)]
    [InlineData("\"inline_bot_buttons\": [ [ { \"type\": \"callback\", \"text\": \"Next\" } ] ]", false)]
    public void Map_EditedMessage_GetsAnEditDateOnlyWhenNoReactionExplainsIt(string extra, bool expectedEdited)
    {
        // Arrange
        var mapper = new TelegramExportMessageMapper(TelegramExportChatType.Group, "3003", new TelegramExportDiagnostics());
        var separator = extra.Length == 0 ? string.Empty : ", ";
        var json = TelegramExportJson.Message(5, 11, extra: $"\"edited\": \"{Edited}\", \"edited_unixtime\": \"1704110400\"{separator}{extra}");

        // Act
        var message = mapper.Map(TelegramExportJson.Parse(json)).GetValueOrDefault().Message;

        // Assert
        message.EditDate.Should().Be(expectedEdited ? new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc) : null);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalSignalsViewTests
{
    private static readonly DateTime Anchor = ChatSignalScenarios.Anchor;

    // Fetched after every summarized message, so it hides none of the signals.
    private static readonly DateTime CurrentListDay = Anchor.AddDays(30);

    private static string Key(string id, DialogKind kind = DialogKind.Private) => GlobalPresentationContext.ChatKey(kind, id);

    private static HashSet<string> Keys(params string[] ids) => [.. ids.Select(id => Key(id))];

    private static IEnumerable<string> ChatIdsOf(IEnumerable<SignalSentence> sentences) =>
        sentences.Select(sentence => sentence.Signal.Chat.DialogId);

    [Fact]
    public void BotsAndChatsWithNewMessages_GetNoSignals()
    {
        // Arrange
        var result = new GlobalAnalysisResult(
            [ChatSignalScenarios.Steady(), ChatSignalScenarios.GoneQuiet("bot", 40), ChatSignalScenarios.GoneQuiet("stale", 40), ChatSignalScenarios.GoneQuiet("person", 40)]);

        // Act
        var view = new GlobalSignalsView(result, CurrentListDay, Keys("bot"), Keys("bot", "stale"));

        // Assert
        ChatIdsOf(view.Signals).Should().Equal("person");
    }

    [Fact]
    public void Sections_FollowTheKindOrder_StrongestFirstWithinAKind()
    {
        // Arrange
        var result = new GlobalAnalysisResult(
            [ChatSignalScenarios.Steady(), ChatSignalScenarios.GoneQuiet("quiet-30", 30), ChatSignalScenarios.NewAndBusy("new"), ChatSignalScenarios.GoneQuiet("quiet-60", 60)]);

        // Act
        var view = new GlobalSignalsView(result, CurrentListDay);

        // Assert
        view.Sections.Select(section => section.Kind).Should().Equal(
            ChatSignalKind.Quiet, ChatSignalKind.Newcomer, ChatSignalKind.Streak, ChatSignalKind.Milestone);
        ChatIdsOf(view.Sections[0].Sentences).Should().Equal("quiet-60", "quiet-30");
        view.Signals.Should().Equal(view.Sections.SelectMany(section => section.Sentences));
    }

    [Fact]
    public void GroupScope_GetsTheSameKinds_AndPrivateKeysNeverExcludeAGroup()
    {
        // Arrange
        var result = new GlobalAnalysisResult(
        [
            ChatSignalScenarios.Steady(DialogKind.Group),
            ChatSignalScenarios.GoneQuiet("same-id-as-a-bot", 40, DialogKind.Group),
            ChatSignalScenarios.GoneQuiet("stale", 40, DialogKind.Group),
            ChatSignalScenarios.NewAndBusy("new", DialogKind.Group),
        ]);

        // Act
        var view = new GlobalSignalsView(
            result,
            CurrentListDay,
            nonHumanChatKeys: Keys("same-id-as-a-bot"),
            newMessagesChatKeys: new HashSet<string> { Key("stale", DialogKind.Group) });

        // Assert
        view.Sections.Select(section => section.Kind).Should().Equal(
            ChatSignalKind.Quiet, ChatSignalKind.Newcomer, ChatSignalKind.Streak, ChatSignalKind.Milestone);
        ChatIdsOf(view.Sections[0].Sentences).Should().Equal("same-id-as-a-bot");
        view.Signals.Should().AllSatisfy(sentence => sentence.Signal.Chat.DialogKind.Should().Be(DialogKind.Group));
        view.Sections[0].Sentences[0].Text.Should().Contain("the group used to write");
    }

    [Fact]
    public void AsOf_IsTheScopesLastActiveDay()
    {
        // Arrange
        var result = new GlobalAnalysisResult([ChatSignalScenarios.GoneQuiet("quiet", 30), Summaries.FromDays("latest", [(Anchor.AddDays(2), 1)])]);

        // Act
        var view = new GlobalSignalsView(result, CurrentListDay);

        // Assert
        view.AsOf.Should().Be(Anchor.AddDays(2));
    }

    [Fact]
    public void AnEmptyScope_HasNoSignalsAndNoDay()
    {
        // Act
        var view = new GlobalSignalsView(new GlobalAnalysisResult([]), chatListDay: null);

        // Assert
        view.HasSignals.Should().BeFalse();
        view.Sections.Should().BeEmpty();
        view.AsOf.Should().BeNull();
        view.IsChatListBehind.Should().BeFalse("without a day to judge against no list is behind it");
    }

    [Fact]
    public void AChatListOlderThanTheSignals_HidesQuietAndCooling_AndKeepsTheOtherKinds()
    {
        // Arrange
        var result = new GlobalAnalysisResult(
            [ChatSignalScenarios.Steady(), ChatSignalScenarios.GoneQuiet("quiet", 40), ChatSignalScenarios.CoolingDown("cooling"), ChatSignalScenarios.NewAndBusy("new")]);

        // Act
        var current = new GlobalSignalsView(result, Anchor);
        var behind = new GlobalSignalsView(result, Anchor.AddDays(-1));

        // Assert
        current.IsChatListBehind.Should().BeFalse("a list fetched on the signals' day already shows its new messages");
        current.Sections.Select(section => section.Kind).Should().Equal(
            ChatSignalKind.Quiet, ChatSignalKind.Cooling, ChatSignalKind.Newcomer, ChatSignalKind.Streak, ChatSignalKind.Milestone);
        behind.IsChatListBehind.Should().BeTrue();
        behind.ChatListDay.Should().Be(Anchor.AddDays(-1));
        behind.Sections.Select(section => section.Kind).Should().Equal(
            ChatSignalKind.Newcomer, ChatSignalKind.Streak, ChatSignalKind.Milestone);
    }

    [Fact]
    public void AChatListThatCannotChange_IsNeverBehind_EvenWithoutADate()
    {
        // Arrange
        var result = new GlobalAnalysisResult([ChatSignalScenarios.Steady(), ChatSignalScenarios.GoneQuiet("quiet", 40), ChatSignalScenarios.CoolingDown("cooling")]);

        // Act
        var view = new GlobalSignalsView(result, chatListDay: null, chatListCanChange: false);

        // Assert
        view.IsChatListBehind.Should().BeFalse();
        view.ChatListNote.Should().BeNull();
        view.Sections.Select(section => section.Kind).Should().Contain([ChatSignalKind.Quiet, ChatSignalKind.Cooling]);
    }

    [Fact]
    public void AChatListWithoutADate_HidesQuietAndCooling()
    {
        // Arrange
        var result = new GlobalAnalysisResult([ChatSignalScenarios.Steady(), ChatSignalScenarios.GoneQuiet("quiet", 40), ChatSignalScenarios.CoolingDown("cooling")]);

        // Act
        var view = new GlobalSignalsView(result, chatListDay: null);

        // Assert
        view.IsChatListBehind.Should().BeTrue();
        view.ChatListDay.Should().BeNull();
        view.HasSignals.Should().BeFalse();
    }
}

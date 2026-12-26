using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ComparedChatsSelectionTests
{
    private static readonly GlobalAnalysisResult Result = new(
        [Summaries.Chat("small", 10), Summaries.Chat("big", 100), Summaries.Chat("mid", 40)],
        new GlobalStatisticsOptions { MinMessagesPerChat = 50 });

    private static readonly GlobalAnalysisResult SevenChats =
        Summaries.Result([.. Enumerable.Range(1, 7)
            .Select(i => Summaries.Chat(string.Create(CultureInfo.InvariantCulture, $"c{i}"), 100 - i))]);

    private static string Key(string dialogId) => GlobalPresentationContext.ChatKey(DialogKind.Private, dialogId);

    private static string Keys(params string[] dialogIds) => string.Join(",", dialogIds.Select(Key));

    private static IReadOnlyList<string>? Resolve(string? cmpValue, string? highlighted = null) =>
        ComparedChatsSelection.Resolve(Result, ComparedChatsSelection.ParseQueryValue(cmpValue), highlighted);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" , ")]
    public void ParseQueryValue_IsNull_WithoutAKey(string? value) =>
        ComparedChatsSelection.ParseQueryValue(value).Should().BeNull();

    [Fact]
    public void ParseQueryValue_SkipsEmptyEntries_AndCountsARepeatedKeyOnce() =>
        ComparedChatsSelection.ParseQueryValue("1:a, ,1:b,,1:a").Should().Equal("1:a", "1:b");

    [Fact]
    public void QueryValue_RoundTrips() =>
        ComparedChatsSelection.ParseQueryValue(ComparedChatsSelection.ToQueryValue([Key("a"), Key("b"), Key("c")]))
            .Should().Equal(Key("a"), Key("b"), Key("c"));

    [Fact]
    public void Resolve_DefaultsToTheTwoBusiestChats()
    {
        Resolve(null).Should().Equal(Key("big"), Key("mid"));
        Resolve("").Should().Equal(Key("big"), Key("mid"));
    }

    [Fact]
    public void Resolve_StartsFromTheHighlightedChat_UntilTheChatsArePicked()
    {
        Resolve(null, highlighted: Key("mid")).Should().Equal(Key("mid"), Key("big"));
        Resolve(Keys("small", "big"), highlighted: Key("mid")).Should().Equal(Key("small"), Key("big"));
    }

    [Fact]
    public void Resolve_KeepsAPickedPair_ChatsBelowTheRankingFloorIncluded() =>
        Resolve(Keys("small", "mid")).Should().Equal(Key("small"), Key("mid"));

    [Fact]
    public void Resolve_KeepsUpToFiveChats_InTheirOrder() =>
        ComparedChatsSelection.Resolve(SevenChats, ComparedChatsSelection.ParseQueryValue(Keys("c5", "c1", "c7", "c3", "c2")), null)
            .Should().Equal(Key("c5"), Key("c1"), Key("c7"), Key("c3"), Key("c2"));

    [Fact]
    public void Resolve_KeepsTheFirstFive_OfSixChats() =>
        ComparedChatsSelection.Resolve(SevenChats, ComparedChatsSelection.ParseQueryValue(Keys("c1", "c2", "c3", "c4", "c5", "c6")), null)
            .Should().Equal(Key("c1"), Key("c2"), Key("c3"), Key("c4"), Key("c5"));

    [Fact]
    public void Resolve_CountsFiveChats_AfterDroppingAnUnknownKey() =>
        ComparedChatsSelection.Resolve(SevenChats, ComparedChatsSelection.ParseQueryValue(Keys("gone", "c1", "c2", "c3", "c4", "c5")), null)
            .Should().Equal(Key("c1"), Key("c2"), Key("c3"), Key("c4"), Key("c5"));

    [Fact]
    public void Resolve_TopsUpASingleKey_WithTheBusiestOtherChat() =>
        Resolve(Key("small")).Should().Equal(Key("small"), Key("big"));

    [Fact]
    public void Resolve_NeverComparesAChatWithItself()
    {
        Resolve(Keys("big", "big")).Should().Equal(Key("big"), Key("mid"));
        ComparedChatsSelection.Resolve(Result, [Key("mid"), Key("small"), Key("mid")], null)
            .Should().Equal(Key("mid"), Key("small"));
    }

    [Fact]
    public void Resolve_DropsAKeyOfTheOtherScope()
    {
        var groupKey = GlobalPresentationContext.ChatKey(DialogKind.Group, "small");

        Resolve($"{groupKey},{Key("small")}").Should().Equal(Key("small"), Key("big"));
        Resolve($"{Key("small")},{groupKey},{Key("mid")}").Should().Equal(Key("small"), Key("mid"));
    }

    [Fact]
    public void Resolve_DropsAKeyOfAChatThatIsGone() =>
        Resolve(Keys("mid", "gone"), highlighted: Key("gone")).Should().Equal(Key("mid"), Key("big"));

    [Fact]
    public void Resolve_IsNull_WithFewerThanTwoChats()
    {
        var single = new GlobalAnalysisResult([Summaries.Chat("only", 10)]);

        ComparedChatsSelection.Resolve(single, null, null).Should().BeNull();
    }

    [Fact]
    public void WithNextChat_AppendsTheBusiestChatNotComparedYet() =>
        ComparedChatsSelection.WithNextChat(SevenChats, [Key("c3"), Key("c1")])
            .Should().Equal(Key("c3"), Key("c1"), Key("c2"));

    [Fact]
    public void WithNextChat_IsNull_AtFiveChats() =>
        ComparedChatsSelection.WithNextChat(SevenChats, [Key("c1"), Key("c2"), Key("c3"), Key("c4"), Key("c5")])
            .Should().BeNull();

    [Fact]
    public void WithNextChat_IsNull_OnceEveryChatOfTheScopeIsCompared() =>
        ComparedChatsSelection.WithNextChat(Result, [Key("big"), Key("mid"), Key("small")]).Should().BeNull();

    [Fact]
    public void Without_DropsTheChatAtTheIndex_KeepingTheOrder() =>
        ComparedChatsSelection.Without([Key("c1"), Key("c2"), Key("c3")], 1).Should().Equal(Key("c1"), Key("c3"));

    [Fact]
    public void Without_IsNull_ForOneOfTheLastTwoChats() =>
        ComparedChatsSelection.Without([Key("c1"), Key("c2")], 0).Should().BeNull();
}

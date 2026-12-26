using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalRecordsViewTests
{
    private static GlobalRecordsView View(params ChatSummary[] summaries) => View(showCommonWords: false, summaries);

    private static GlobalRecordsView View(bool showCommonWords, params ChatSummary[] summaries) =>
        new(Summaries.Result(summaries), showCommonWords);

    private static ChatSummary Base(string id, ChatSummarySide all) => Summaries.Chat($"{id}-id") with { Name = id, All = all };

    [Fact]
    public void PresentRecords_ExposeTheirHolders_WithResolvedChatNames()
    {
        // Arrange
        var all = new ChatSummarySide
        {
            MessagesCount = 20,
            HourCounts = BuildHours(peakHour: 9),
            MessagesPerDay = [new() { Date = new DateTime(2021, 5, 1), MessagesCount = 20 }],
            WordCounts = new() { ["hello"] = 5 },
            EmojiCounts = new() { ["😀"] = 3 },
        };
        var chat = Base("Alice", all) with
        {
            BiggestDayDate = new DateTime(2021, 5, 1),
            BiggestDayMessagesCount = 20,
            LongestMessageChars = 500,
            LongestMessagePreview = "a very long message",
            LongestMessageIsOwner = true,
            LongestCallSeconds = 3600,
            LongestStreakDays = 7,
            LongestStreakStart = new DateTime(2021, 5, 1),
            LongestStreakEnd = new DateTime(2021, 5, 7),
            MostReactedMessageReactions = 12,
            MostReactedMessagePreview = "reacted",
        };

        // Act
        var view = View(chat);

        // Assert
        var records = view.Records;
        view.HasAnyRecord.Should().BeTrue();
        view.NameOf(records.BiggestSingleChatDay?.Chat).Should().Be("Alice");
        view.NameOf(records.LongestMessage?.Chat).Should().Be("Alice");
        view.NameOf(records.LongestCall?.Chat).Should().Be("Alice");
        view.NameOf(records.LongestSingleChatStreak?.Chat).Should().Be("Alice");
        view.NameOf(records.MostReactedMessage?.Chat).Should().Be("Alice");
        view.NameOf(records.OldestChat?.Chat).Should().Be("Alice");
        view.TopWord.Should().NotBeNull();
        records.TopEmoji.Should().NotBeNull();
        records.BiggestMergedDay.Should().NotBeNull();
        records.LongestMergedStreak.Should().NotBeNull();
        records.BusiestHour.Should().NotBeNull();
    }

    [Fact]
    public void AbsentRecords_AreNull_AndResolveToDash()
    {
        // Arrange
        var chat = Base("Bare", new ChatSummarySide { MessagesCount = 5 });

        // Act
        var view = View(chat);

        // Assert
        var records = view.Records;
        records.LongestMessage.Should().BeNull();
        view.NameOf(records.LongestMessage?.Chat).Should().Be("—");
        records.LongestCall.Should().BeNull();
        view.NameOf(records.LongestCall?.Chat).Should().Be("—");
        records.MostReactedMessage.Should().BeNull();
        records.BiggestSingleChatDay.Should().BeNull();
        records.LongestSingleChatStreak.Should().BeNull();
        view.TopWord.Should().BeNull();
        records.TopEmoji.Should().BeNull();
        records.BiggestMergedDay.Should().BeNull();
    }

    [Fact]
    public void HasAnyRecord_IsFalse_ForAScopeWithNoMessages()
    {
        // Act & Assert
        View(Base("Silent", new ChatSummarySide { MessagesCount = 0 })).HasAnyRecord.Should().BeFalse();
    }

    [Fact]
    public void NameOf_FallsBackFromNameToNoNameToDash()
    {
        // Arrange
        var view = View();

        // Act & Assert
        view.NameOf(null).Should().Be("—");
        view.NameOf(new GlobalChatRef { Name = "Bob", DialogId = "1" }).Should().Be("Bob");
        view.NameOf(new GlobalChatRef { Name = "", DialogId = "123" }).Should().Be("No name · 123");
        view.NameOf(new GlobalChatRef { Name = "123", DialogId = "123" }).Should().Be("No name · 123");
    }

    [Fact]
    public void RecordsOneChatHoldsAlone_NameThatChat()
    {
        // Arrange — Alice writes every day of the week, Bob once outside it, so all chats together have Alice's days.
        var week = Enumerable.Range(0, 7).Select(offset => new ChatSummaryDailyCount { Date = WeekStart.AddDays(offset), MessagesCount = 3 + offset });
        var alice = Streaker("Alice", [.. week]);
        var bob = Streaker("Bob", [new() { Date = WeekStart.AddDays(20), MessagesCount = 2 }]);

        // Act
        var view = View(alice, bob);

        // Assert
        view.BiggestDayAllInOneChat!.Chat.Name.Should().Be("Alice");
        view.LongestStreakAllInOneChat!.Chat.Name.Should().Be("Alice");
    }

    [Fact]
    public void RecordsSeveralChatsMakeTogether_NameNoSingleChat()
    {
        // Arrange — Bob writes on Alice's biggest day and the day after her week, so both records outgrow her own.
        var week = Enumerable.Range(0, 7).Select(offset => new ChatSummaryDailyCount { Date = WeekStart.AddDays(offset), MessagesCount = 3 + offset });
        var alice = Streaker("Alice", [.. week]);
        var bob = Streaker("Bob", [new() { Date = WeekStart.AddDays(6), MessagesCount = 2 }, new() { Date = WeekStart.AddDays(7), MessagesCount = 2 }]);

        // Act
        var view = View(alice, bob);

        // Assert
        view.BiggestDayAllInOneChat.Should().BeNull();
        view.LongestStreakAllInOneChat.Should().BeNull();
    }

    private static readonly DateTime WeekStart = new(2021, 5, 1);

    private static ChatSummary Streaker(string id, List<ChatSummaryDailyCount> days)
    {
        var biggest = days.MaxBy(day => day.MessagesCount)!;
        return Base(id, new ChatSummarySide { MessagesCount = days.Sum(day => day.MessagesCount), MessagesPerDay = days }) with
        {
            BiggestDayDate = biggest.Date,
            BiggestDayMessagesCount = biggest.MessagesCount,
            LongestStreakDays = (days[^1].Date - days[0].Date).Days + 1,
            LongestStreakStart = days[0].Date,
            LongestStreakEnd = days[^1].Date,
        };
    }

    private static int[] BuildHours(int peakHour)
    {
        var hours = new int[24];
        hours[peakHour] = 10;
        return hours;
    }

    [Fact]
    public void TopWord_IsTheFirstWordTheCommonWordsChoiceShows()
    {
        // Arrange
        var chat = Base("Alice", new ChatSummarySide
        {
            MessagesCount = 5,
            WordCounts = new() { ["тебе"] = 9, ["завтра"] = 5 },
        });

        // Act
        var hidden = View(showCommonWords: false, chat);
        var shown = View(showCommonWords: true, chat);

        // Assert
        hidden.TopWord!.Token.Should().Be("завтра");
        shown.TopWord!.Token.Should().Be("тебе");
    }

    [Fact]
    public void TopWord_CountsThreeLetterWords_AndSkipsShorterOnes()
    {
        // Arrange
        var chat = Base("Alice", new ChatSummarySide
        {
            MessagesCount = 5,
            WordCounts = new() { ["ок"] = 20, ["рэп"] = 9, ["завтра"] = 5 },
        });

        // Act
        var view = View(chat);

        // Assert
        view.TopWord!.Token.Should().Be("рэп");
    }
}

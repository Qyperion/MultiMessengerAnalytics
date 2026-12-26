using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class RapidFireMessagingAnalysisTests
{
    private static readonly DateTime BaseDate = new(2024, 6, 1, 12, 0, 0);

    [Fact]
    public void WordByWordBurst_AllMessagesAreRapidFire()
    {
        // Arrange — the canonical pattern: one thought split into five short messages seconds apart.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", "привіт", BaseDate),
            Message("2", "user1", "як", BaseDate.AddSeconds(5)),
            Message("3", "user1", "справи", BaseDate.AddSeconds(10)),
            Message("4", "user1", "що робиш", BaseDate.AddSeconds(15)),
            Message("5", "user1", "увечері?", BaseDate.AddSeconds(20)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(100);
        result.RapidFireBurstsCount.Should().Be(1);
        result.AverageBurstSize.Should().Be(5);
        result.LongestBurstSize.Should().Be(5);
    }

    [Fact]
    public void SameShortMessagesWithLongGaps_AreNotRapidFire()
    {
        // Arrange — identical texts, but each message is its own thought (10-minute gaps).
        var users = SingleUser();
        var messages = Enumerable.Range(0, 5)
            .Select(i => Message((i + 1).ToString(CultureInfo.InvariantCulture), "user1", "привіт", BaseDate.AddMinutes(i * 10)))
            .ToList();

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(0);
        result.RapidFireBurstsCount.Should().Be(0);
        result.AverageBurstSize.Should().BeNull();
        result.LongestBurstSize.Should().BeNull();
    }

    [Fact]
    public void RapidChainOfLongMessages_IsNotRapidFire()
    {
        // Arrange — four 20-word paragraphs seconds apart: time-dense, but full thoughts, not "word per message" style.
        var users = SingleUser();
        var messages = Enumerable.Range(0, 4)
            .Select(i => Message((i + 1).ToString(CultureInfo.InvariantCulture), "user1", Words(20), BaseDate.AddSeconds(i * 10)))
            .ToList();

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(0);
        result.RapidFireBurstsCount.Should().Be(0);
    }

    [Fact]
    public void MixedTraffic_PercentageIsMessageWeighted()
    {
        // Arrange — a 3-message burst plus two standalone messages: 3 of 5 messages are rapid-fire.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", "ну", BaseDate),
            Message("2", "user1", "добре", BaseDate.AddSeconds(5)),
            Message("3", "user1", "давай", BaseDate.AddSeconds(10)),
            Message("4", "user1", "окреме повідомлення", BaseDate.AddMinutes(20)),
            Message("5", "user1", "ще одне окреме", BaseDate.AddMinutes(40)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(60);
        result.RapidFireBurstsCount.Should().Be(1);
        result.LongestBurstSize.Should().Be(3);
    }

    [Fact]
    public void GapExactlyAtThreshold_JoinsBurst()
    {
        // Arrange
        var users = SingleUser();
        var maxGap = TimeSpan.FromSeconds(45);
        var messages = new List<Message>
        {
            Message("1", "user1", "раз", BaseDate),
            Message("2", "user1", "два", BaseDate.AddSeconds(45)),
            Message("3", "user1", "три", BaseDate.AddSeconds(90)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users, new StatisticsConfiguration { RapidFireMaxIntraBurstGap = maxGap });

        // Assert
        analysis.UsersResults.Single().RapidFireMessagesPercentage.Should().Be(100);
    }

    [Fact]
    public void GapJustAboveThreshold_SplitsThoughts()
    {
        // Arrange
        var users = SingleUser();
        var maxGap = TimeSpan.FromSeconds(45);
        var messages = new List<Message>
        {
            Message("1", "user1", "раз", BaseDate),
            Message("2", "user1", "два", BaseDate.AddSeconds(46)),
            Message("3", "user1", "три", BaseDate.AddSeconds(92)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users, new StatisticsConfiguration { RapidFireMaxIntraBurstGap = maxGap });

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(0);
        result.RapidFireBurstsCount.Should().Be(0);
    }

    [Fact]
    public void BurstShorterThanMinSize_DoesNotQualify()
    {
        // Arrange — two rapid short messages, default minimum burst size is 3.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", "ну", BaseDate),
            Message("2", "user1", "ок", BaseDate.AddSeconds(5)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(0);
        result.RapidFireBurstsCount.Should().Be(0);
    }

    [Fact]
    public void MedianWordsAtThreshold_Qualifies()
    {
        // Arrange — word counts [1, 4, 9]: the median (4) is at the default cap, the long outlier does not disqualify.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", Words(1), BaseDate),
            Message("2", "user1", Words(4), BaseDate.AddSeconds(5)),
            Message("3", "user1", Words(9), BaseDate.AddSeconds(10)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        analysis.UsersResults.Single().RapidFireMessagesPercentage.Should().Be(100);
    }

    [Fact]
    public void MedianWordsAboveThreshold_DoesNotQualify()
    {
        // Arrange — word counts [4, 5, 9]: the median (5) exceeds the default cap of 4.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", Words(4), BaseDate),
            Message("2", "user1", Words(5), BaseDate.AddSeconds(5)),
            Message("3", "user1", Words(9), BaseDate.AddSeconds(10)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        analysis.UsersResults.Single().RapidFireMessagesPercentage.Should().Be(0);
    }

    [Fact]
    public void OtherUsersReply_BreaksChain()
    {
        // Arrange — an active back-and-forth is a fast dialog, not rapid-fire spam.
        var users = TwoUsers();
        var messages = new List<Message>
        {
            Message("1", "user1", "ну", BaseDate),
            Message("2", "user1", "слухай", BaseDate.AddSeconds(5)),
            Message("3", "user2", "що?", BaseDate.AddSeconds(10)),
            Message("4", "user1", "та", BaseDate.AddSeconds(15)),
            Message("5", "user1", "нічого", BaseDate.AddSeconds(20)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var user1Result = analysis.UsersResults.Single(r => r.Username == "User One");
        user1Result.RapidFireMessagesPercentage.Should().Be(0);
        user1Result.RapidFireBurstsCount.Should().Be(0);
    }

    [Fact]
    public void SingleCharMessages_AreCounted()
    {
        // Arrange — "?", ")", "+" are peak fragmentation, so 1-char messages count.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", "?", BaseDate),
            Message("2", "user1", ")", BaseDate.AddSeconds(5)),
            Message("3", "user1", "+", BaseDate.AddSeconds(10)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        analysis.UsersResults.Single().RapidFireMessagesPercentage.Should().Be(100);
    }

    [Fact]
    public void ForwardedMessages_AreIgnored()
    {
        // Arrange — forwarding a batch of posts is not the user's own typing style.
        var users = SingleUser();
        var messages = Enumerable.Range(0, 3)
            .Select(i => Message((i + 1).ToString(CultureInfo.InvariantCulture), "user1", "короткий текст", BaseDate.AddSeconds(i * 5), isForwarded: true))
            .ToList();

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(0);
        result.RapidFireBurstsCount.Should().Be(0);
    }

    [Fact]
    public void ServiceMessagesWithoutAuthor_DoNotBreakChains()
    {
        // Arrange
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", "раз", BaseDate),
            Message("2", null!, "service", BaseDate.AddSeconds(2)),
            Message("3", "user1", "два", BaseDate.AddSeconds(4)),
            Message("4", "user1", "три", BaseDate.AddSeconds(8)),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        analysis.UsersResults.Single().RapidFireMessagesPercentage.Should().Be(100);
    }

    [Fact]
    public void SameSecondBurst_IsCountedWithFiniteValues()
    {
        // Arrange — three short messages with identical timestamps (paste/album pattern).
        var users = SingleUser();
        var messages = Enumerable.Range(0, 3)
            .Select(i => Message((i + 1).ToString(CultureInfo.InvariantCulture), "user1", "ок", BaseDate))
            .ToList();

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var result = analysis.UsersResults.Single();
        result.RapidFireMessagesPercentage.Should().Be(100);
        result.LongestBurstSize.Should().Be(3);
    }

    [Fact]
    public void EmptyMessages_YieldEmptyResults()
    {
        // Arrange

        // Act
        var analysis = AnalysisModules.RapidFire([], SingleUser());

        // Assert
        analysis.UsersResults.Should().BeEmpty();
    }

    [Fact]
    public void UserWithoutTextMessages_GetsZeroResult()
    {
        // Arrange
        var users = TwoUsers();
        var messages = new List<Message>
        {
            Message("1", "user1", "привіт", BaseDate),
        };

        // Act
        var analysis = AnalysisModules.RapidFire(messages, users);

        // Assert
        var idleResult = analysis.UsersResults.Single(r => r.Username == "User Two");
        idleResult.RapidFireMessagesPercentage.Should().Be(0);
        idleResult.RapidFireBurstsCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 3, 4)]
    [InlineData(45, 1, 4)]
    [InlineData(45, 3, 0)]
    public void InvalidThresholds_Throw(int gapSeconds, int minBurstSize, int maxMedianWords)
    {
        // Arrange
        var messages = new List<Message> { Message("1", "user1", "привіт", BaseDate) };

        // Act
        var construction = () => AnalysisModules.RapidFire(
            messages, SingleUser(), new StatisticsConfiguration
            {
                RapidFireMaxIntraBurstGap = TimeSpan.FromSeconds(gapSeconds),
                RapidFireMinBurstSize = minBurstSize,
                RapidFireMaxMedianWordsPerMessage = maxMedianWords,
            });

        // Assert
        construction.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Constructor_RequiresOrderedMessages_ProducesSameResultForShuffledInputAfterReorderInDialog()
    {
        // Arrange — 20 short messages with known timestamps forming a single rapid-fire burst.
        var users = SingleUser();
        var ordered = Enumerable.Range(0, 20)
            .Select(i => Message((i + 1).ToString(CultureInfo.InvariantCulture), "user1", "hello world", BaseDate.AddSeconds(i * 5)))
            .ToList();
        var reversed = ordered.AsEnumerable().Reverse().ToList();

        // Act — DialogStatistics sorts before forwarding, so both inputs should yield identical metrics.
        var sortedDialog = Analyses.PrivateChat("d", "Dialog", ordered, users);
        var reversedDialog = Analyses.PrivateChat("d", "Dialog", reversed, users);

        // Assert
        var sortedResult = sortedDialog.RapidFireMessaging.UsersResults.Single();
        var reversedResult = reversedDialog.RapidFireMessaging.UsersResults.Single();
        reversedResult.RapidFireMessagesPercentage.Should().Be(sortedResult.RapidFireMessagesPercentage);
        reversedResult.LongestBurstSize.Should().Be(sortedResult.LongestBurstSize);
        sortedResult.RapidFireMessagesPercentage.Should().Be(100);
    }

    [Fact]
    public void DialogStatistics_RespectsConfiguredThresholds()
    {
        // Arrange — a 2-message burst qualifies only when the configured minimum burst size is lowered to 2.
        var users = SingleUser();
        var messages = new List<Message>
        {
            Message("1", "user1", "ну", BaseDate),
            Message("2", "user1", "ок", BaseDate.AddSeconds(5)),
        };
        var configuration = new StatisticsConfiguration { RapidFireMinBurstSize = 2 };

        // Act
        var statistics = new DialogAnalysisResult(
            "d", "Dialog", messages, users, configuration, DialogKind.Private);

        // Assert
        statistics.RapidFireMessaging.UsersResults.Single().RapidFireMessagesPercentage.Should().Be(100);
    }

    private static Message Message(string id, string fromId, string text, DateTime date, bool isForwarded = false) =>
        new() { MessageId = id, FromId = fromId, Text = text, Date = date, IsForwarded = isForwarded };

    private static string Words(int count) => string.Join(" ", Enumerable.Repeat("слово", count));

    private static List<User> SingleUser() =>
        [new() { Id = "user1", FirstName = "Test", LastName = "User" }];

    private static List<User> TwoUsers() =>
    [
        new() { Id = "user1", FirstName = "User", LastName = "One" },
        new() { Id = "user2", FirstName = "User", LastName = "Two" },
    ];
}

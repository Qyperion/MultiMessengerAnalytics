using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends;

public class TrendStatisticsTests
{
    private static Message Text(string userId, DateTime date, string text) =>
        new() { MessageId = Guid.NewGuid().ToString(), FromId = userId, Date = date, Text = text };

    private static Message Linked(string userId, DateTime date, string text, TextEntity entity) =>
        new() { MessageId = Guid.NewGuid().ToString(), FromId = userId, Date = date, Text = text, Entities = [entity] };

    private static TrendStatistics Build(IReadOnlyCollection<Message> messages, IReadOnlyList<DialogSession>? sessions = null)
    {
        var users = TestUsers.AliceAndBob();
        return new(DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()), users, sessions ?? []);
    }

    [Fact]
    public void MonthlySummary_FillsEmptyPeriods_WithZeroVolumeAndNullAverages()
    {
        // Arrange — January and March have text; February is silent.
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 10, 9, 0, 0), "aaaa"),
            Text("u2", new DateTime(2024, 1, 20, 9, 0, 0), "bb"),
            Text("u1", new DateTime(2024, 3, 5, 9, 0, 0), "ccc"),
        };

        // Act
        var all = Build(messages).Summaries[TrendPeriodGrouping.Month].Single(series => series.UserId is null);

        // Assert
        all.Points.Select(point => point.PeriodStart.Month).Should().Equal(1, 2, 3);
        all.Points.Select(point => point.MessagesCount).Should().Equal(2, 0, 1);

        all.Points[0].MeanMessageLength.Should().Be(3); // (4 + 2) / 2
        all.Points[1].MeanMessageLength.Should().BeNull();
        all.Points[2].MeanMessageLength.Should().Be(3);
    }

    [Fact]
    public void Summaries_ContainAggregateAndOneSeriesPerUser()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 10, 9, 0, 0), "one"),
            Text("u2", new DateTime(2024, 1, 11, 9, 0, 0), "two"),
        };

        // Act
        var series = Build(messages).Summaries[TrendPeriodGrouping.Month];

        // Assert
        series.Should().HaveCount(3);
        series.Count(s => s.UserId is null).Should().Be(1);
        series.Select(s => s.UserId).Should().Contain([null, "u1", "u2"]);
    }

    [Fact]
    public void Summaries_ListUsersInTheGivenOrder_NotInTheOrderOfTheirFirstMessages()
    {
        // Arrange — u2 writes first, yet the registry lists u1 first.
        var messages = new List<Message>
        {
            Text("u2", new DateTime(2024, 1, 10, 9, 0, 0), "two"),
            Text("ghost", new DateTime(2024, 1, 10, 10, 0, 0), "boo"),
            Text("u1", new DateTime(2024, 1, 11, 9, 0, 0), "one"),
        };

        // Act
        var series = Build(messages).Summaries[TrendPeriodGrouping.Month];

        // Assert — an author missing from the registry follows the listed ones.
        series.Select(s => s.UserId).Should().Equal(null, "u1", "u2", "ghost");
    }

    [Fact]
    public void Composition_ClassifiesEachMessageIntoExactlyOnePriorityCategory()
    {
        // Arrange
        var month = new DateTime(2024, 1, 10, 12, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "fwd", FromId = "u1", Date = month, Text = "forwarded text", IsForwarded = true },
            new() { MessageId = "photo", FromId = "u1", Date = month, Text = "caption", Media = new() { Type = MediaType.Photo } },
            new() { MessageId = "voice", FromId = "u1", Date = month, Media = new() { Type = MediaType.VoiceMsg } },
            new() { MessageId = "call", FromId = "u1", Date = month, Call = new Call { Type = CallType.AudioCall } },
            Text("u2", month, "look at https://example.com here"),
            Text("u2", month, "😂😂"),
            Text("u2", month, "hi"),
            Text("u2", month, new string('x', 250)),
            Text("u2", month, "this is a perfectly normal message"),
        };

        // Act
        var period = Build(messages).Composition[TrendPeriodGrouping.Month].Single();

        // Assert
        period.TotalMessages.Should().Be(9);
        period.Counts[MessageCompositionCategory.Forwarded].Should().Be(1);
        period.Counts[MessageCompositionCategory.Media].Should().Be(1);
        period.Counts[MessageCompositionCategory.VoiceVideo].Should().Be(1);
        period.Counts[MessageCompositionCategory.Call].Should().Be(1);
        period.Counts[MessageCompositionCategory.Link].Should().Be(1);
        period.Counts[MessageCompositionCategory.EmojiOnly].Should().Be(1);
        period.Counts[MessageCompositionCategory.MicroText].Should().Be(1);
        period.Counts[MessageCompositionCategory.LongText].Should().Be(1);
        period.Counts[MessageCompositionCategory.NormalText].Should().Be(1);
        period.Counts.Values.Sum().Should().Be(period.TotalMessages);
    }

    [Fact]
    public void Composition_CountsAsALink_WhatLinksByHostCounts()
    {
        // Arrange
        var month = new DateTime(2024, 3, 10, 12, 0, 0);
        const string productName = "we moved the service to ASP.NET Core";
        var messages = new List<Message>
        {
            Linked("u1", month, "the whole post is behind this sentence",
                new TextEntity { Type = TextEntityType.TextUrl, Offset = 4, Length = 10, Url = "https://habr.com/post" }),
            Text("u1", month, "the package is on nuget.org already"),
            Linked("u2", month, productName,
                new TextEntity { Type = TextEntityType.Url, Offset = productName.IndexOf("ASP.NET", StringComparison.Ordinal), Length = 7 }),
            Text("u2", month, "it answers on http://localhost:5000 now"),
        };

        // Act
        var period = Build(messages).Composition[TrendPeriodGrouping.Month].Single();

        // Assert
        period.Counts[MessageCompositionCategory.Link].Should().Be(2, "a hidden text link and a bare site are links");
        period.Counts[MessageCompositionCategory.NormalText].Should().Be(2, "a product name and a host without a domain are not");
    }

    [Fact]
    public void SessionTrends_BucketBySessionStart_AndSuppressMediansBelowThreshold()
    {
        // Arrange — 2 sessions start in January, 3 in March; February has none.
        var sessions = new List<DialogSession>
        {
            Session(new DateTime(2024, 1, 5, 10, 0, 0), messageCount: 2, durationMinutes: 5, gapBeforeMinutes: null),
            Session(new DateTime(2024, 1, 20, 10, 0, 0), messageCount: 4, durationMinutes: 10, gapBeforeMinutes: 60),
            Session(new DateTime(2024, 3, 3, 10, 0, 0), messageCount: 1, durationMinutes: 0, gapBeforeMinutes: 120),
            Session(new DateTime(2024, 3, 10, 10, 0, 0), messageCount: 5, durationMinutes: 20, gapBeforeMinutes: 200),
            Session(new DateTime(2024, 3, 25, 10, 0, 0), messageCount: 3, durationMinutes: 15, gapBeforeMinutes: 90),
        };
        var messages = new List<Message> { Text("u1", new DateTime(2024, 1, 5, 10, 0, 0), "x") };

        // Act
        var periods = Build(messages, sessions).SessionTrends[TrendPeriodGrouping.Month];

        // Assert
        periods.Select(p => p.PeriodStart.Month).Should().Equal(1, 2, 3);

        var january = periods[0];
        january.SessionsCount.Should().Be(2);
        january.MeanMessagesPerSession.Should().Be(3); // (2 + 4) / 2
        january.MedianMessagesPerSession.Should().BeNull(); // fewer than 3 sessions

        periods[1].SessionsCount.Should().Be(0);
        periods[1].MeanMessagesPerSession.Should().BeNull();

        var march = periods[2];
        march.SessionsCount.Should().Be(3);
        march.MedianMessagesPerSession.Should().Be(3); // median of {1, 3, 5}
        march.SingleMessageSessionSharePercent.Should().BeApproximately(100.0 / 3, 0.001);
    }

    [Fact]
    public void HourlyByYear_CountsMessagesPerHourWithinEachYear()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2023, 6, 1, 9, 0, 0), "a"),
            Text("u1", new DateTime(2023, 6, 1, 9, 30, 0), "b"),
            Text("u1", new DateTime(2023, 6, 1, 22, 0, 0), "c"),
            Text("u1", new DateTime(2024, 6, 1, 9, 0, 0), "d"),
        };

        // Act
        var hourly = Build(messages).HourlyByYear;

        // Assert
        hourly.Select(year => year.Year).Should().Equal(2023, 2024);
        hourly[0].CountsByHour[9].Should().Be(2);
        hourly[0].CountsByHour[22].Should().Be(1);
        hourly[0].TotalForYear.Should().Be(3);
        hourly[1].CountsByHour[9].Should().Be(1);
    }

    [Fact]
    public void QuarterAndYearGroupings_ProduceCoarserPeriodAxes()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2023, 2, 1, 9, 0, 0), "a"),
            Text("u1", new DateTime(2024, 8, 1, 9, 0, 0), "b"),
        };

        // Act
        var trends = Build(messages);

        // Assert
        trends.Summaries[TrendPeriodGrouping.Quarter].Single(s => s.UserId is null).Points.Should().HaveCount(7);
        trends.Summaries[TrendPeriodGrouping.Year].Single(s => s.UserId is null).Points.Should().HaveCount(2);
    }

    [Fact]
    public void EmptyMessages_ProduceEmptyButPresentGroupings()
    {
        // Arrange & Act
        var trends = Build([]);

        // Assert
        trends.Summaries[TrendPeriodGrouping.Month].Should().BeEmpty();
        trends.Composition[TrendPeriodGrouping.Year].Should().BeEmpty();
        trends.SessionTrends[TrendPeriodGrouping.Quarter].Should().BeEmpty();
        trends.Balance[TrendPeriodGrouping.Month].Should().BeEmpty();
        trends.Initiative[TrendPeriodGrouping.Month].Should().BeEmpty();
        trends.ReplyTrends[TrendPeriodGrouping.Month].Should().BeEmpty();
        trends.PeriodHighlights[TrendPeriodGrouping.Month].Should().BeEmpty();
        trends.HourlyByYear.Should().BeEmpty();
        trends.WeekdayByYear.Should().BeEmpty();
    }

    [Fact]
    public void Summary_ComputesReactionQuestionAndMonologueMetrics()
    {
        // Arrange — a 3-message u1 run (monologue at default min length 3), then u2; one question; reactions on the first.
        var jan = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = jan, Text = "hello there", Reactions = [new Reaction { Emoji = "👍", Count = 2 }] },
            new() { MessageId = "2", FromId = "u1", Date = jan.AddMinutes(1), Text = "how are you?" },
            new() { MessageId = "3", FromId = "u1", Date = jan.AddMinutes(2), Text = "still here" },
            new() { MessageId = "4", FromId = "u2", Date = jan.AddMinutes(3), Text = "fine" },
        };

        // Act
        var point = Build(messages).Summaries[TrendPeriodGrouping.Month].Single(s => s.UserId is null).Points.Single();

        // Assert
        point.MonologueSharePercent.Should().BeApproximately(75, 0.001); // 3 of 4 messages in the u1 run
        point.QuestionSharePercent.Should().BeApproximately(25, 0.001); // 1 of 4 text messages
        point.MeanReactionsPerMessage.Should().BeApproximately(0.5, 0.001); // 2 reactions over 4 messages
        point.ReactionCoveragePercent.Should().BeApproximately(25, 0.001); // 1 of 4 messages reacted to
    }

    [Fact]
    public void Balance_TracksSharesAndScorePerPeriod()
    {
        // Arrange
        var jan = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            Text("u1", jan, "a"), Text("u1", jan.AddMinutes(1), "b"), Text("u1", jan.AddMinutes(2), "c"),
            Text("u2", jan.AddMinutes(3), "d"),
        };

        // Act
        var period = Build(messages).Balance[TrendPeriodGrouping.Month].Single();

        // Assert
        period.SharePercentByUserId["u1"].Should().BeApproximately(75, 0.001);
        period.SharePercentByUserId["u2"].Should().BeApproximately(25, 0.001);
        period.BalanceScore.Should().BeApproximately(0.5, 0.001); // 1 - normalized deviation
    }

    [Fact]
    public void Initiative_AttributesEachSilenceBreakerToItsPeriod()
    {
        // Default initiative gap threshold is 6h, so each message below starts a new initiative.

        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 1, 10, 0, 0), "opener"),
            Text("u2", new DateTime(2024, 1, 1, 18, 0, 0), "8h later"),
            Text("u1", new DateTime(2024, 1, 2, 10, 0, 0), "16h later"),
        };

        // Act
        var period = Build(messages).Initiative[TrendPeriodGrouping.Month].Single();

        // Assert
        period.Total.Should().Be(3);
        period.SharePercentByUserId["u1"].Should().BeApproximately(200.0 / 3, 0.001);
        period.SharePercentByUserId["u2"].Should().BeApproximately(100.0 / 3, 0.001);
    }

    [Fact]
    public void ReplyTrends_ComputeResponseTimesFromReplyPairs()
    {
        // Arrange
        var jan = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "a", FromId = "u1", Date = jan, Text = "x" },
            new() { MessageId = "b", FromId = "u2", Date = jan.AddMinutes(5), Text = "y", ReplyToMessageId = "a" },
            new() { MessageId = "c", FromId = "u1", Date = jan.AddMinutes(20), Text = "z", ReplyToMessageId = "b" },
            new() { MessageId = "d", FromId = "u2", Date = jan.AddMinutes(50), Text = "w", ReplyToMessageId = "c" },
        };

        // Act
        var period = Build(messages).ReplyTrends[TrendPeriodGrouping.Month].Single();

        // Assert
        period.MedianResponseMinutes.Should().BeApproximately(15, 0.001); // 5, 15, 30 minutes
    }

    [Fact]
    public void PeriodHighlights_PickTopWordAndEmoji()
    {
        // Arrange
        var jan = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            Text("u1", jan, "coffee coffee please"),
            Text("u2", jan.AddMinutes(1), "coffee 😂😂😂"),
        };

        // Act
        var period = Build(messages).PeriodHighlights[TrendPeriodGrouping.Month].Single();

        // Assert
        period.TopWords.Should().ContainSingle();
        period.TopWords[0].Word.Should().Be("coffee");
        period.TopWords[0].Count.Should().Be(3);
        period.TopEmoji.Should().Be("😂");
        period.TopEmojiCount.Should().Be(3);
    }

    [Fact]
    public void PeriodHighlights_BreakATieOrdinally_NotByFirstUse()
    {
        // Arrange — "знаю" and "сегодня", 😂 and 👍 are used equally often; the later-used ones sort first.
        var jan = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            Text("u1", jan, "сегодня сегодня сегодня 👍👍👍"),
            Text("u2", jan.AddMinutes(1), "знаю знаю знаю 😂😂😂"),
        };

        // Act
        var period = Build(messages).PeriodHighlights[TrendPeriodGrouping.Month].Single();

        // Assert
        period.TopWords[0].Word.Should().Be("знаю");
        period.TopEmoji.Should().Be(new[] { "👍", "😂" }.Order(StringComparer.Ordinal).First());
    }

    [Fact]
    public void PeriodHighlights_NameNoWordOrEmoji_UsedOnlyOnceOrTwice()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2017, 5, 3, 10, 0, 0), "фильм фильм ✅"),
            Text("u2", new DateTime(2017, 5, 4, 10, 0, 0), "завтра ✅"),
            Text("u1", new DateTime(2017, 6, 3, 10, 0, 0), "фильм ✅ 😂😂😂"),
            Text("u2", new DateTime(2017, 6, 4, 10, 0, 0), "фильм фильм"),
        };

        // Act
        var periods = Build(messages).PeriodHighlights[TrendPeriodGrouping.Month];

        // Assert
        periods[0].TopWords.Should().BeEmpty();
        periods[0].TopEmoji.Should().BeEmpty();
        periods[0].TopEmojiCount.Should().Be(0);
        periods[1].TopWords.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Word = "фильм", Count = 3 });
        periods[1].TopEmoji.Should().Be("😂");
        periods[1].TopEmojiCount.Should().Be(3);
    }

    [Fact]
    public void PeriodHighlights_CountThreeLetterWords_AndSkipShorterOnes()
    {
        // Arrange
        var jan = new DateTime(2024, 1, 1, 10, 0, 0);
        var messages = new List<Message>
        {
            Text("u1", jan, "рэп рэп ок ок ок завтра"),
            Text("u2", jan.AddMinutes(1), "рэп ок завтра"),
        };

        // Act
        var period = Build(messages).PeriodHighlights[TrendPeriodGrouping.Month].Single();

        // Assert
        period.TopWords[0].Word.Should().Be("рэп");
        period.TopWords[0].Count.Should().Be(3);
    }

    [Fact]
    public void SessionTrends_CountSessionStartersPerUser()
    {
        // Arrange
        var sessions = new List<DialogSession>
        {
            RoleSession(new DateTime(2024, 1, 5, 10, 0, 0), starter: "u1", closer: "u2"),
            RoleSession(new DateTime(2024, 1, 20, 10, 0, 0), starter: "u2", closer: "u2"),
        };
        var messages = new List<Message> { Text("u1", new DateTime(2024, 1, 5, 10, 0, 0), "x") };

        // Act
        var period = Build(messages, sessions).SessionTrends[TrendPeriodGrouping.Month].Single(p => p.SessionsCount > 0);

        // Assert
        period.StarterCountByUserId["u1"].Should().Be(1);
        period.StarterCountByUserId["u2"].Should().Be(1);
    }

    [Fact]
    public void WeekdayByYear_BucketsByDayOfWeek()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 1, 9, 0, 0), "mon"), // Monday
            Text("u1", new DateTime(2024, 1, 6, 9, 0, 0), "sat"), // Saturday
        };

        // Act
        var year = Build(messages).WeekdayByYear.Single();

        // Assert
        year.CountsByWeekday[(int)DayOfWeek.Monday].Should().Be(1);
        year.CountsByWeekday[(int)DayOfWeek.Saturday].Should().Be(1);
        year.TotalForYear.Should().Be(2);
    }

    [Fact]
    public void AllGroupings_WithinOneMonth_ProduceExactlyOnePeriodEach()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 5, 3, 9, 0, 0), "a"),
            Text("u2", new DateTime(2024, 5, 20, 9, 0, 0), "b"),
        };

        // Act
        var trends = Build(messages);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            trends.Summaries[grouping].Single(series => series.UserId is null).Points.Should().HaveCount(1, "summaries for {0}", grouping);
            trends.Composition[grouping].Should().HaveCount(1, "composition for {0}", grouping);
            trends.Balance[grouping].Should().HaveCount(1, "balance for {0}", grouping);
            trends.PeriodHighlights[grouping].Should().HaveCount(1, "highlights for {0}", grouping);
        }
    }

    [Fact]
    public void Balance_PeriodAxisSpansUnattributedMessages_ButExcludesThemFromShares()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u3", new DateTime(2024, 1, 15, 9, 0, 0), "ghost"), // u3 is not in TestUsers.AliceAndBob()
            Text("u1", new DateTime(2024, 2, 10, 9, 0, 0), "a"),
            Text("u1", new DateTime(2024, 2, 11, 9, 0, 0), "b"),
            Text("u2", new DateTime(2024, 2, 12, 9, 0, 0), "c"),
        };

        // Act
        var balance = Build(messages).Balance[TrendPeriodGrouping.Month];

        // Assert
        balance.Select(period => period.PeriodStart.Month).Should().Equal(1, 2);

        balance[0].TotalMessages.Should().Be(0); // only the unattributed u3 message falls in January
        balance[0].BalanceScore.Should().BeNull();

        balance[1].TotalMessages.Should().Be(3);
        balance[1].SharePercentByUserId["u1"].Should().BeApproximately(200.0 / 3, 0.001);
        balance[1].SharePercentByUserId["u2"].Should().BeApproximately(100.0 / 3, 0.001);
    }

    [Fact]
    public void Summaries_AggregateSeriesCountsUnattributedMessages()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u3", new DateTime(2024, 1, 15, 9, 0, 0), "ghost"),
            Text("u1", new DateTime(2024, 2, 10, 9, 0, 0), "a"),
            Text("u2", new DateTime(2024, 2, 11, 9, 0, 0), "b"),
        };

        // Act
        var all = Build(messages).Summaries[TrendPeriodGrouping.Month].Single(series => series.UserId is null);

        // Assert
        all.Points.Select(point => point.PeriodStart.Month).Should().Equal(1, 2);
        all.Points[0].MessagesCount.Should().Be(1); // u3 counted in the aggregate
        all.Points[1].MessagesCount.Should().Be(2);
    }

    [Fact]
    public void ServiceLines_CountOnlyInComposition()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 10, 9, 0, 0), "one"),
            TestMessages.Service("s1", new DateTime(2024, 1, 10, 10, 0, 0)),
            Text("u2", new DateTime(2024, 1, 11, 9, 0, 0), "two"),
            TestMessages.Service("s2", new DateTime(2024, 1, 12, 23, 0, 0)),
        };

        // Act
        var trends = Build(messages);

        // Assert
        var series = trends.Summaries[TrendPeriodGrouping.Month];
        series.Single(s => s.UserId is null).Points.Single().MessagesCount
            .Should().Be(2)
            .And.Be(series.Where(s => s.UserId is not null).Sum(s => s.Points.Single().MessagesCount));
        trends.PeriodHighlights[TrendPeriodGrouping.Month].Single().MessagesCount.Should().Be(2);
        trends.HourlyByYear.Single().TotalForYear.Should().Be(2);
        trends.HourlyByYear.Single().CountsByHour[23].Should().Be(0);
        trends.WeekdayByYear.Single().TotalForYear.Should().Be(2);
        trends.Composition[TrendPeriodGrouping.Month].Single().TotalMessages.Should().Be(4);
    }

    [Theory]
    [InlineData(TrendPeriodGrouping.Month, "2024-01-01", 31)]
    [InlineData(TrendPeriodGrouping.Year, "2024-01-01", 366)]
    [InlineData(TrendPeriodGrouping.Year, "2025-01-01", 0)]
    public void ActiveDays_OfAChatThatWritesEveryNight_AreNoMoreThanTheCalendarHolds(
        TrendPeriodGrouping grouping, string periodStart, int activeDays)
    {
        // Arrange — every day of 2024 at 20:00 and past the midnight that opens it, which is still the day before's.
        var firstDay = new DateTime(2024, 1, 1);
        List<Message> messages =
        [
            .. Enumerable.Range(0, 366).SelectMany(day => new[]
            {
                Text("u1", firstDay.AddDays(day).AddHours(1), "night"),
                Text("u2", firstDay.AddDays(day).AddHours(20), "evening"),
            }),
            Text("u1", new DateTime(2025, 1, 1, 1, 0, 0), "night"),
        ];

        // Act
        var points = Build(messages).Summaries[grouping].Single(series => series.UserId is null).Points;

        // Assert
        points.Single(point => point.PeriodStart == DateTime.Parse(periodStart, CultureInfo.InvariantCulture)).ActiveDays.Should().Be(activeDays);
    }

    [Fact]
    public void ServiceLinesYearsAwayFromTheMessages_StretchNoAxis()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Service("joined", new DateTime(2020, 3, 1, 10, 0, 0)),
            Text("u1", new DateTime(2024, 1, 10, 9, 0, 0), "one"),
            TestMessages.Service("theme", new DateTime(2024, 1, 10, 10, 0, 0)),
            Text("u2", new DateTime(2024, 2, 11, 9, 0, 0), "two"),
            TestMessages.Service("pin", new DateTime(2026, 5, 1, 10, 0, 0)),
        };

        // Act
        var trends = Build(messages);

        // Assert
        DateTime[] months = [new(2024, 1, 1), new(2024, 2, 1)];
        trends.Summaries[TrendPeriodGrouping.Month].Should()
            .OnlyContain(series => series.Points.Select(point => point.PeriodStart).SequenceEqual(months));
        trends.Balance[TrendPeriodGrouping.Month].Select(period => period.PeriodStart).Should().Equal(months);
        trends.PeriodHighlights[TrendPeriodGrouping.Month].Select(period => period.PeriodStart).Should().Equal(months);
        trends.Composition[TrendPeriodGrouping.Month].Select(period => period.PeriodStart).Should().Equal(months);
        trends.Composition[TrendPeriodGrouping.Month].Select(period => period.TotalMessages).Should().Equal(2, 1);
        trends.Composition[TrendPeriodGrouping.Year].Select(period => period.TotalMessages).Should().Equal(3);
    }

    [Fact]
    public void ServiceLinesAlone_ProduceEmptyGroupings()
    {
        // Arrange & Act
        var trends = Build([TestMessages.Service("s1", new DateTime(2024, 1, 10, 10, 0, 0))]);

        // Assert
        trends.Summaries[TrendPeriodGrouping.Month].Should().BeEmpty();
        trends.Composition[TrendPeriodGrouping.Month].Should().BeEmpty();
    }

    [Fact]
    public void Initiative_ExcludesSilenceBreaksFromUsersAbsentInRegistry()
    {
        // Default initiative gap threshold is 6h, so each message below starts a new initiative.

        // Arrange
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 1, 10, 0, 0), "opener"),
            Text("u3", new DateTime(2024, 1, 1, 18, 0, 0), "ghost breaks silence"),
            Text("u2", new DateTime(2024, 1, 2, 10, 0, 0), "later"),
        };

        // Act
        var period = Build(messages).Initiative[TrendPeriodGrouping.Month].Single();

        // Assert
        period.Total.Should().Be(2); // u3's initiative is not attributed to a registered user
        period.SharePercentByUserId["u1"].Should().Be(50);
        period.SharePercentByUserId["u2"].Should().Be(50);
        period.SharePercentByUserId.Should().NotContainKey("u3");
    }

    [Fact]
    public void NoTextMessages_CountInVolume_ButProduceNullTextMetricsAndEmptyHighlights()
    {
        // Arrange
        var may = new DateTime(2024, 5, 3, 9, 0, 0);
        var messages = new List<Message>
        {
            new() { MessageId = "v1", FromId = "u1", Date = may, Media = new() { Type = MediaType.VoiceMsg } },
            new() { MessageId = "p1", FromId = "u2", Date = may.AddMinutes(1), Media = new() { Type = MediaType.Photo } },
        };

        var trends = Build(messages);

        // Act
        var point = trends.Summaries[TrendPeriodGrouping.Month].Single(series => series.UserId is null).Points.Single();

        // Assert
        point.MessagesCount.Should().Be(2);
        point.TextMessagesCount.Should().Be(0);
        point.MeanMessageLength.Should().BeNull();

        var highlight = trends.PeriodHighlights[TrendPeriodGrouping.Month].Single();
        highlight.MessagesCount.Should().Be(2);
        highlight.TopWords.Should().BeEmpty();
    }

    [Fact]
    public void VocabularyRichness_StaysLevel_WhenTheSameVocabularyFillsAQuietAndABusyMonth()
    {
        // Arrange — January holds 60 messages, February 600, both drawn from one 200-word vocabulary.
        var random = new Random(7);
        var messages = new List<Message>();
        messages.AddRange(Drawn(random, new DateTime(2024, 1, 1, 9, 0, 0), count: 60));
        messages.AddRange(Drawn(random, new DateTime(2024, 2, 1, 9, 0, 0), count: 600));

        // Act
        var points = Build(messages).Summaries[TrendPeriodGrouping.Month].Single(series => series.UserId is null).Points;

        // Assert — distinct ÷ total would read 0.3 against 0.03.
        points[0].VocabularyRichness.Should().BeApproximately(points[1].VocabularyRichness!.Value, 0.02);
    }

    [Fact]
    public void VocabularyRichness_IsNull_ForAPeriodShorterThanOneWindow()
    {
        // Arrange — one word short of a window in January, a full window in February.
        int window = StatisticsConstants.Vocabulary.RichnessWindowWords;
        var messages = new List<Message>
        {
            Text("u1", new DateTime(2024, 1, 5, 9, 0, 0), WordsText(window - 1)),
            Text("u1", new DateTime(2024, 2, 5, 9, 0, 0), WordsText(window)),
        };

        // Act
        var points = Build(messages).Summaries[TrendPeriodGrouping.Month].Single(series => series.UserId is null).Points;

        // Assert
        points[0].VocabularyRichness.Should().BeNull();
        points[1].VocabularyRichness.Should().Be(1);
    }

    [Fact]
    public void VocabularyRichness_HardlyDependsOnTheOrderOfMessages()
    {
        // Arrange — the same 300 messages of one month, written in two different orders.
        var texts = DrawnTexts(new Random(11), count: 300);
        var order = new Random(3);
        var shuffled = texts.OrderBy(_ => order.Next()).ToList();

        // Act
        double? inOrder = RichnessOf(texts);
        double? reordered = RichnessOf(shuffled);

        // Assert
        inOrder.Should().NotBeNull();
        reordered.Should().BeApproximately(inOrder!.Value, 0.01);
    }

    [Fact]
    public void MovingTypeTokenRatio_AveragesTheDistinctShareOfEveryWindow_AcrossMessages()
    {
        // Arrange — windows of three: "a b a" holds 2 distinct words, "b a c" 3.
        string[][] messageWords = [["a", "b"], ["a", "c"]];

        // Act
        double? ratio = MovingTypeTokenRatio.Of(messageWords, windowWords: 3);

        // Assert
        ratio.Should().BeApproximately((2 + 3) / 6.0, 1e-12);
    }

    private static double? RichnessOf(IReadOnlyList<string> texts)
    {
        var start = new DateTime(2024, 3, 1, 9, 0, 0);
        var messages = texts.Select((text, index) => Text("u1", start.AddMinutes(index), text)).ToList();
        return Build(messages).Summaries[TrendPeriodGrouping.Month].Single(series => series.UserId is null).Points.Single().VocabularyRichness;
    }

    private static List<Message> Drawn(Random random, DateTime start, int count) =>
        DrawnTexts(random, count)
            .Select((text, index) => Text(index % 2 == 0 ? "u1" : "u2", start.AddMinutes(index), text))
            .ToList();

    private static List<string> DrawnTexts(Random random, int count)
    {
        const int wordsPerMessage = 10;
        const int vocabularySize = 200;
        return Enumerable.Range(0, count)
            .Select(_ => string.Join(' ', Enumerable.Range(0, wordsPerMessage).Select(_ => SyntheticWord(random.Next(vocabularySize)))))
            .ToList();
    }

    private static string WordsText(int distinctWords) =>
        string.Join(' ', Enumerable.Range(0, distinctWords).Select(SyntheticWord));

    private static string SyntheticWord(int index) => "w" + index.ToString("D4", CultureInfo.InvariantCulture);

    private static DialogSession RoleSession(DateTime start, string starter, string closer) =>
        new()
        {
            Index = 0,
            Start = start,
            End = start.AddMinutes(5),
            Messages =
            [
                new Message { MessageId = $"{start.Ticks}-s", FromId = starter, Date = start },
                new Message { MessageId = $"{start.Ticks}-e", FromId = closer, Date = start.AddMinutes(5) },
            ],
            GapBefore = null,
        };

    private static DialogSession Session(DateTime start, int messageCount, int durationMinutes, int? gapBeforeMinutes) =>
        new()
        {
            Index = 0,
            Start = start,
            End = start.AddMinutes(durationMinutes),
            Messages = Enumerable.Range(0, messageCount)
                .Select(i => new Message { MessageId = $"{start.Ticks}-{i}", FromId = "u1", Date = start.AddSeconds(i) })
                .ToList(),
            GapBefore = gapBeforeMinutes.HasValue ? TimeSpan.FromMinutes(gapBeforeMinutes.Value) : null,
        };
}

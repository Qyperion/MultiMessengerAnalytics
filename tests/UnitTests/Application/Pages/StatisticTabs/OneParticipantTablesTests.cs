using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Net;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public partial class OneParticipantTablesTests
{
    private static readonly DateTime Start = new(2024, 3, 4, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task WithOneAuthor_EditsAndRepliesLeaveOutTheTableThatRepeatsTheirTiles()
    {
        // Arrange
        var notes = Chat(["u1"]);

        // Act
        string edits = await RenderTextAsync(typeof(EditStatisticsTab), notes);
        string replies = await RenderTextAsync(typeof(ReplyStatisticsTab), notes);

        // Assert
        edits.Should().Contain("Edits overview").And.NotContain("Edits by user");
        replies.Should().Contain("Explicit replies overview").And.NotContain("Replies by user")
            .And.NotContain("Conversational response time", "a single author never takes a turn after someone else");
    }

    [Fact]
    public async Task WithTwoAuthors_EditsAndRepliesKeepTheirTablesOfEachPerson()
    {
        // Arrange
        var chat = Chat(["u1", "u2"]);

        // Act
        string edits = await RenderTextAsync(typeof(EditStatisticsTab), chat);
        string replies = await RenderTextAsync(typeof(ReplyStatisticsTab), chat);

        // Assert
        edits.Should().Contain("Edits by user");
        replies.Should().Contain("Replies by user").And.Contain("Conversational response time");
    }

    [Fact]
    public async Task WithOneAuthor_ForwardsLeaveOutTheTableThatRepeatsTheirTiles()
    {
        // Act
        string notes = await RenderTextAsync(typeof(ForwardsTab), Lively(["u1"]));
        string chat = await RenderTextAsync(typeof(ForwardsTab), Lively(["u1", "u2"]));

        // Assert
        notes.Should().Contain("Share of messages").And.NotContain("Forwarded messages");
        chat.Should().Contain("Forwarded messages");
    }

    [Fact]
    public async Task WithOneAuthor_QuestionsHaveNoOneToAnswerThem()
    {
        // Act
        string notes = await RenderTextAsync(typeof(QuestionsTab), Lively(["u1"]));
        string chat = await RenderTextAsync(typeof(QuestionsTab), Lively(["u1", "u2"]));

        // Assert
        notes.Should().Contain("Total questions").And.Contain("Questions by month")
            .And.NotContain("Answered by the other person").And.NotContain("Who asks");
        chat.Should().Contain("Answered by the other person").And.Contain("Who asks").And.Contain("Answers given");
    }

    [Fact]
    public void WithOneAuthor_ReactionKindsHaveOneRow()
    {
        // Act
        var notes = new ReactionsProbe(Lively(["u1"]));
        var chat = new ReactionsProbe(Lively(["u1", "u2"]));

        // Assert
        notes.RowNames.Should().ContainSingle().Which.Should().NotBe("All");
        chat.RowNames.Should().HaveCount(3).And.Contain("All");
    }

    [Fact]
    public async Task WithOneAuthor_StyleOverTimeLeavesOutTheShareOfMonologues()
    {
        // Act
        string notes = await RenderTextAsync(typeof(StyleTrendsTab), Lively(["u1"]));
        string chat = await RenderTextAsync(typeof(StyleTrendsTab), Lively(["u1", "u2"]));

        // Assert
        notes.Should().Contain("Question rate %").And.NotContain("In monologues");
        Regex.Count(chat, "In monologues %", RegexOptions.None, TimeSpan.FromSeconds(1))
            .Should().Be(2, "the switch and the compared periods name it");
    }

    [Theory]
    [InlineData(DistributionScaleMode.Absolute)]
    [InlineData(DistributionScaleMode.Percent)]
    public void WithOneAuthor_WordLengthsHaveOneLine_InTheirColor(DistributionScaleMode scale)
    {
        // Act
        var notes = new WordsProbe(Lively(["u1"]), scale);
        var chat = new WordsProbe(Lively(["u1", "u2"]), scale);

        // Assert
        notes.Lines.Should().Equal("u1");
        notes.Colors.Should().Equal(chat.Colors[1]);
        chat.Lines.Should().Equal(null, "u1", "u2");
        chat.Colors.Should().HaveCount(3);
    }

    // Two months of questions, forwards and reacted messages.
    private static DialogAnalysisResult Lively(string[] authorIds)
    {
        var messages = Enumerable.Range(0, 24)
            .Select(index => new Message
            {
                MessageId = $"{index + 1}",
                FromId = authorIds[index % authorIds.Length],
                Date = Start.AddDays(index * 2),
                Text = index % 3 == 0 ? "Shall we meet?" : "See you at the lake",
                IsForwarded = index % 5 < 2,
                Reactions = [new Reaction { Emoji = "👍", Count = 1 }],
            })
            .ToList();

        return Analyses.PrivateChat("p", "Chat", messages, TestUsers.Named(authorIds));
    }

    private sealed class ReactionsProbe : ReactionStatisticsTabComponent
    {
        public ReactionsProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = new ScopedAppState();
        }

        public IReadOnlyList<string> RowNames => [.. KindRows.Select(row => row.Name)];
    }

    private sealed class WordsProbe : WordComparisonTabComponent
    {
        public WordsProbe(DialogAnalysisResult statistics, DistributionScaleMode scale)
        {
            Statistics = statistics;
            AppState = new ScopedAppState();
            LengthDistributionScale = scale;
            OnParametersSet();
        }

        public IReadOnlyList<string?> Lines => [.. LengthDistributionSeries.Select(line => line.UserId)];

        public IReadOnlyList<string> Colors => LengthDistributionOptions.Colors;
    }

    private static DialogAnalysisResult Chat(string[] authorIds)
    {
        var messages = Enumerable.Range(0, 6)
            .Select(index => new Message
            {
                MessageId = $"{index + 1}",
                FromId = authorIds[index % authorIds.Length],
                Date = Start.AddMinutes(index * 5),
                Text = "Note",
                ReplyToMessageId = index > 0 ? $"{index}" : null,
                EditDate = index == 2 ? Start.AddMinutes(index * 5 + 1) : null,
                Reactions = [],
            })
            .ToList();

        return Analyses.PrivateChat("p", "Chat", messages, TestUsers.Named(authorIds));
    }

    private static async Task<string> RenderTextAsync(Type tab, DialogAnalysisResult statistics)
    {
        await using var host = new TabRenderHost(new ScopedAppState());
        var markup = await host.RenderAsync(
            tab, new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = statistics }, []);
        return WebUtility.HtmlDecode(Tag().Replace(markup, " "));
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex Tag();
}

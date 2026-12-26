using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public sealed class DialogStatisticsCharacterizationTests
{
    private static readonly DialogAnalysisResult S = Build();
    private static UserMessagesStatistics Aggregate => S.UsersStatistics[0];
    private static UserMessagesStatistics Alice =>
        S.UsersStatistics.First(u => u.User?.Id == CharacterizationDialog.AliceId);

    private static DialogAnalysisResult Build()
    {
        var (messages, users) = CharacterizationDialog.Build();
        return Analyses.PrivateChat("characterization", "Characterization fixture", messages, users);
    }

    private static double Round(double value) => Math.Round(value, 4, MidpointRounding.ToEven);

    private static double? Round(double? value) => value is { } measured ? Round(measured) : null;

    [Fact]
    public void Fixture_HasExpectedShape()
    {
        // Act & Assert
        S.Messages.Count.Should().Be(842);
        S.Users.Count.Should().Be(2);
        S.YearOverYear.ByYear.Count.Should().Be(3);
        S.BaseChartStatistics.ActivityByMessagesChart!.Count.Should().Be(3);
    }

    [Fact]
    public void Aggregate_CountStatistics()
    {
        // Act & Assert
        Aggregate.CountStatistics.MessagesCount.Should().Be(842);
        Aggregate.CountStatistics.TextMessagesCount.Should().Be(655);
        Aggregate.CountStatistics.LinesCount.Should().Be(655);
        Aggregate.CountStatistics.WordsCount.Should().Be(4323);
        Aggregate.CountStatistics.CharsCount.Should().Be(26060);
        Aggregate.CountStatistics.MedianMessageLength.Should().Be(20);
        Aggregate.CountStatistics.MeanMessageLength.Should().BeApproximately(39.7863, 0.00005);
        Aggregate.CountStatistics.VocabularyDiversity.Should().Be(92);
    }

    [Fact]
    public void Aggregate_MediaAndVoice()
    {
        // Act & Assert
        Aggregate.MediaStatistics.CountOf(MediaType.Photo).Should().Be(9);
        Aggregate.MediaStatistics.CountOf(MediaType.Video).Should().Be(9);
        Aggregate.MediaStatistics.CountOf(MediaType.Audio).Should().Be(9);
        Aggregate.MediaStatistics.CountOf(MediaType.File).Should().Be(9);
        Aggregate.MediaStatistics.LinksCount.Should().Be(49);
        Aggregate.MediaStatistics.CountOf(MediaType.Sticker).Should().Be(9);
        Aggregate.MediaStatistics.CountOf(MediaType.Geo).Should().Be(8);
        Aggregate.MediaStatistics.CountOf(MediaType.VoiceMsg).Should().Be(29);
        Aggregate.MediaStatistics.CountOf(MediaType.VideoMsg).Should().Be(31);
        Aggregate.MediaStatistics.TotalMediaCount.Should().Be(121);

        Aggregate.VoiceMessageAnalysis.VoiceMessagesCount.Should().Be(29);
        Aggregate.VoiceMessageAnalysis.VideoMessagesCount.Should().Be(31);
        Aggregate.VoiceMessageAnalysis.TotalVoiceAndVideoMessagesCount.Should().Be(60);
    }

    [Fact]
    public void Aggregate_Dates()
    {
        // Act & Assert
        Aggregate.DateStatistics.CommunicationDuration.Should().Be(1023);
        Aggregate.DateStatistics.DaysWithMessages.Should().Be(70);
        Aggregate.DateStatistics.DaysWithoutMessages.Should().Be(953);
        Round(Aggregate.DateStatistics.AvgMessageCountPerDay).Should().Be(0.8231);
    }

    [Fact]
    public void Aggregate_Reactions()
    {
        // Act & Assert
        Aggregate.Reactions.TotalReactions.Should().Be(360);
        Aggregate.Reactions.MessagesWithReactions.Should().Be(116);
        Aggregate.Reactions.MaxReactionsOnMessage.Should().Be(6);
        Aggregate.Reactions.UniqueReactionTypes.Should().Be(3);
        Aggregate.Reactions.StandardEmojiReactions.Should().Be(322);
        Aggregate.Reactions.CustomEmojiReactions.Should().Be(38);
    }

    [Fact]
    public void Aggregate_Calls()
    {
        // Act & Assert
        Aggregate.CallStatistics.TotalCallsCount.Should().Be(29);
        Aggregate.CallStatistics.AudioCallsCount.Should().Be(14);
        Aggregate.CallStatistics.VideoCallsCount.Should().Be(15);
        Aggregate.CallStatistics.MissedCallsCount.Should().Be(15);
        Aggregate.CallStatistics.TotalDurationSeconds.Should().Be(5554);

        // A reason-less corpus: missed is the zero-duration total, declined unknowable, group calls absent.
        Aggregate.CallStatistics.CompletedCallsCount.Should().Be(14);
        Aggregate.CallStatistics.DeclinedCallsCount.Should().Be(0);
        Aggregate.CallStatistics.GroupCallsCount.Should().Be(0);
        (Aggregate.CallStatistics.CompletedCallsCount
            + Aggregate.CallStatistics.MissedCallsCount
            + Aggregate.CallStatistics.DeclinedCallsCount).Should().Be(29);
    }

    [Fact]
    public void Aggregate_EngagementAndText()
    {
        // Act & Assert
        Aggregate.Replies.TotalReplies.Should().Be(135);
        Aggregate.Edits.EditedMessagesCount.Should().Be(42);
        Aggregate.QuestionStatistics.QuestionsCount.Should().Be(62);
        Aggregate.WordsStatistics.TotalEmojiOccurrences.Should().Be(86);
        Round(Aggregate.WordsStatistics.MessagesWithEmojiPercentage).Should().Be(9.9237);
        Aggregate.WritingAnalysis.MessagesPattern.SentencesCount.Should().Be(599);
        Aggregate.WritingAnalysis.MessagesPattern.ShoutingMessagesCount.Should().Be(45);
    }

    [Fact]
    public void PerUser_Alice()
    {
        // Act & Assert
        Alice.CountStatistics.MessagesCount.Should().Be(518);
        Alice.CountStatistics.WordsCount.Should().Be(2657);
        Alice.DateStatistics.DaysWithMessages.Should().Be(70);
        Alice.Reactions.TotalReactions.Should().Be(221);
        Alice.QuestionStatistics.QuestionsCount.Should().Be(39);
    }

    [Fact]
    public void Conversations_SessionsMonologuesInitiativesFlow()
    {
        // Act & Assert
        S.SessionStatistics.SessionsCount.Should().Be(136);
        Round(S.SessionStatistics.AverageMessagesPerSession).Should().Be(6.1912);

        S.MonologueStatistics.MinMonologueLength.Should().Be(3);
        S.MonologueStatistics.UsersResults.Count.Should().Be(2);
        S.MonologueStatistics.UsersResults.Sum(r => r.MonologuesCount).Should().Be(48);

        S.InitiativeStatistics.TotalInitiatives.Should().Be(70);

        S.ConversationFlow.AnalyzedTransitionsCount.Should().Be(135);
        S.ConversationFlow.FirstStarterUserId.Should().Be("1");
    }

    [Fact]
    public void Time_SynchronyReciprocityHighlightsOpeners()
    {
        // Act & Assert
        S.DailyOpenerStatistics.TotalDays.Should().Be(70);
        Round(S.ActivitySynchrony.OverallSyncScore).Should().Be(0.9514);
        Round(S.Reciprocity.OverallBalanceScore).Should().Be(0.7696);
        S.Highlights.CommunicationDays.Should().Be(1023);
        S.Highlights.LongestMonologueLength.Should().Be(8);
        S.RapidFireMessaging.UsersResults.Count.Should().Be(2);
    }

    [Fact]
    public void Questions_Aggregate()
    {
        // Act & Assert
        S.Questions.TotalQuestions.Should().Be(62);
        Round(S.Questions.AnsweredPercentage).Should().Be(58.0645);
    }

    [Fact]
    public void Trends_MonthSummaries()
    {
        // Arrange & Act
        var monthSummaries = S.TrendStatistics.Summaries[TrendPeriodGrouping.Month];
        var allSeries = monthSummaries.First(x => x.UserId is null);

        // Assert
        monthSummaries.Count.Should().Be(3);
        allSeries.Points.Count.Should().Be(34);
        allSeries.Points[0].MessagesCount.Should().Be(48);
        allSeries.Points[0].PeriodStart.Year.Should().Be(2021);
        allSeries.Points[0].PeriodStart.Month.Should().Be(1);
    }

    [Fact]
    public void Build_IsDeterministic()
    {
        // Arrange
        var (messagesA, usersA) = CharacterizationDialog.Build();
        var (messagesB, _) = CharacterizationDialog.Build();
        var statsA = Analyses.PrivateChat("d", "d", messagesA, usersA);

        // Act
        var statsB = Analyses.PrivateChat("d", "d", messagesB, usersA);

        // Assert
        messagesB.Count.Should().Be(messagesA.Count);
        statsB.UsersStatistics[0].CountStatistics.WordsCount
            .Should().Be(statsA.UsersStatistics[0].CountStatistics.WordsCount);
        statsB.SessionStatistics.SessionsCount.Should().Be(statsA.SessionStatistics.SessionsCount);
        Round(statsB.Reciprocity.OverallBalanceScore)
            .Should().Be(Round(statsA.Reciprocity.OverallBalanceScore));
    }
}

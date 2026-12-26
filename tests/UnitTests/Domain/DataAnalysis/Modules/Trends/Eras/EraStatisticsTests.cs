using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends.Eras;

public class EraStatisticsTests
{
    [Fact]
    public void AChatOfTwo_WeighsItsTwoSides()
    {
        // Act
        var eras = Analyses.OneMessagePerAuthor(DialogKind.Private, "u1", "u2").Eras;

        // Assert
        eras.Dimensions.Should().Equal(
            EraDimension.Volume, EraDimension.Balance, EraDimension.ReplyTime, EraDimension.Initiative, EraDimension.MessageLength);
    }

    [Theory]
    [InlineData("u1", "u2", "u3")]
    [InlineData("u1", "u2")]
    public void AGroup_CountsItsAuthors_EvenWhenTwoOfThemWrite(params string[] authors)
    {
        // Act
        var eras = Analyses.OneMessagePerAuthor(DialogKind.Group, authors).Eras;

        // Assert
        eras.Dimensions.Should().Equal(EraDimension.Volume, EraDimension.ActiveMembers, EraDimension.ReplyTime, EraDimension.MessageLength);
        eras.FirstParticipantId.Should().BeNull();
    }

    [Theory]
    [InlineData(DialogKind.Private)]
    [InlineData(DialogKind.Group)]
    public void AChatOfOneAuthor_HasOnlyItsPaceAndLength(DialogKind kind)
    {
        // Act
        var eras = Analyses.OneMessagePerAuthor(kind, "u1", "u1").Eras;

        // Assert
        eras.Dimensions.Should().Equal(EraDimension.Volume, EraDimension.MessageLength);
        eras.FirstParticipantId.Should().BeNull();
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    public void AHistoryWithoutAMessageInAWholeWeek_HasNoEras_HoweverLongItsSilence(int daysFromTheFirstWholeWeek, bool hasEras)
    {
        // Arrange — the chat begins on a Wednesday, so its first whole week starts on 8 January.
        var wednesday = new DateTime(2024, 1, 3, 9, 0, 0);
        var firstWholeWeek = new DateTime(2024, 1, 8, 9, 0, 0);
        var analysis = Analyses.PrivateChat(
            "p", "Private",
            [TestMessages.Text("1", "u1", wednesday), TestMessages.Text("2", "u2", firstWholeWeek.AddDays(daysFromTheFirstWholeWeek))],
            TestUsers.AliceAndBob());

        // Act
        var eras = analysis.Eras.Analyze(penaltyFactor: 1, new CoveredDays(analysis.FirstCoveredDay, wednesday.Date.AddYears(1)));

        // Assert
        eras.Periods.Should().HaveCountGreaterThan(40);
        eras.HasEras.Should().Be(hasEras);
    }

    [Fact]
    public void TheFirstParticipant_IsTheAnalysissFirst_TheOwnerAheadOfWhoeverWroteFirst()
    {
        // Arrange: Bob wrote first, the owner Alice is pinned first.
        var start = new DateTime(2024, 1, 1, 9, 0, 0);
        var analysis = new DialogAnalysisResult(
            "p", "Private",
            [TestMessages.Text("1", "u2", start), TestMessages.Text("2", "u1", start.AddMinutes(1))],
            TestUsers.AliceAndBob(), new StatisticsConfiguration(), DialogKind.Private,
            participantOrder: ["u1", "u2"]);

        // Act & Assert
        analysis.Eras.FirstParticipantId.Should().Be("u1").And.Be(analysis.ParticipantsStatistics[0].MemberId);
    }

    [Fact]
    public void WithoutAPinnedOrder_TheFirstParticipantIsWhoWroteFirst_AsOnEveryOtherTab()
    {
        // Act
        var analysis = Analyses.OneMessagePerAuthor(DialogKind.Private, "u2", "u1");

        // Assert
        analysis.Eras.FirstParticipantId.Should().Be("u2").And.Be(analysis.ParticipantsStatistics[0].MemberId);
    }
}

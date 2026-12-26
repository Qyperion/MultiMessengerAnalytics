using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

using static MultiMessengerAnalytics.Application.Models.Global.ChatTableColumns;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ChatTableColumnsTests
{
    // The comparison table's visible width at 1920×1080, the smallest viewport the UI targets.
    private const int FullHdTableWidthPx = 1563;

    [Fact]
    public void DefaultKeys_ArePerScope_InTableOrder()
    {
        // Act & Assert
        DefaultKeys(isGroup: false).Should().Equal(
            ChatTableColumns.Messages, CharsShare, MyShare, AverageLength, MessagesPerActiveDay, Media, Calls, SharedGroups, Initiative, Response, Last,
            Recency);
        DefaultKeys(isGroup: true).Should().Equal(
            ChatTableColumns.Messages, MyShare, Participants, MyRank, GroupGini, AverageLength, MessagesPerActiveDay, Media, Initiative,
            Response, Last, Recency);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultSet_FitsAFullHdViewportWithoutScrolling(bool isGroup)
    {
        // Act
        var width = TotalWidthPx(VisibleKeys(isGroup, selectedKeys: null));

        // Assert
        width.Should().BeLessThanOrEqualTo(FullHdTableWidthPx);
    }

    [Fact]
    public void OfferedColumns_LeaveOutWhatTheScopeCannotShow()
    {
        // Act & Assert
        OfferedIn(isGroup: false).Select(column => column.Key).Should().NotContain([Participants, MyRank, GroupGini]);
        OfferedIn(isGroup: true).Select(column => column.Key).Should().NotContain([Balance, Calls]);
        All.Select(column => column.Key).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Normalize_KeepsTableOrder_AndDropsKeysTheScopeDoesNotOffer()
    {
        // Act
        var normalized = Normalize(isGroup: true, [Streak, Balance, "bogus", ChatTableColumns.Messages]);

        // Assert
        normalized.Should().Equal(ChatTableColumns.Messages, Streak);
    }

    [Fact]
    public void Normalize_TreatsTheDefaultSetAsNoSelection()
    {
        // Act & Assert
        Normalize(isGroup: false, selectedKeys: null).Should().BeNull();
        Normalize(isGroup: false, DefaultKeys(isGroup: false).Reverse()).Should().BeNull();
        Normalize(isGroup: false, []).Should().BeEmpty();
    }

    [Theory]
    [InlineData(SourceData.All, false, SharedGroups)]
    [InlineData(SourceData.All & ~SourceData.Calls, true, Calls)]
    public void Normalize_TreatsTheDefaultsOfWhatIsOffered_AsNoSelection(SourceData known, bool hasGroupsInCommon, string notOffered)
    {
        // Arrange
        string[] offeredDefaults = [.. DefaultKeys(isGroup: false).Where(key => key != notOffered)];

        // Act & Assert
        Normalize(isGroup: false, offeredDefaults, known, hasGroupsInCommon).Should().BeNull();
        Normalize(isGroup: false, DefaultKeys(isGroup: false), known, hasGroupsInCommon).Should().BeNull();
        Normalize(isGroup: false, offeredDefaults).Should().Equal(offeredDefaults);
        VisibleKeys(isGroup: false, selectedKeys: null, known, hasGroupsInCommon).Should().BeEquivalentTo(offeredDefaults);
    }

    [Fact]
    public void VisibleKeys_FallBackToTheDefaultSet_OnlyWithoutASelection()
    {
        // Act & Assert
        VisibleKeys(isGroup: false, selectedKeys: null).Should().BeEquivalentTo(DefaultKeys(isGroup: false));
        VisibleKeys(isGroup: false, [Streak]).Should().BeEquivalentTo([Streak]);
        VisibleKeys(isGroup: false, []).Should().BeEmpty();
    }

    [Fact]
    public void QueryValue_RoundTrips_AndTellsAnEmptySelectionFromNone()
    {
        // Act & Assert
        ParseQueryValue(ToQueryValue([ChatTableColumns.Messages, Streak, Last])).Should().Equal(ChatTableColumns.Messages, Streak, Last);
        ParseQueryValue(string.Empty).Should().BeEmpty();
        ParseQueryValue(null).Should().BeNull();
    }

    [Fact]
    public void TotalWidth_CountsThePinnedChatColumn()
    {
        // Act & Assert
        TotalWidthPx(new HashSet<string>()).Should().Be(ChatColumnWidthPx);
        TotalWidthPx(new HashSet<string> { ChatTableColumns.Messages }).Should().Be(ChatColumnWidthPx + Get(ChatTableColumns.Messages).WidthPx);
    }

    [Fact]
    public void HintOf_NamesTheThresholdsOfTheGivenSettings()
    {
        // Arrange
        var configuration = new StatisticsConfiguration
        {
            DayBoundary = new DayBoundary(5),
            InitiativeGapThreshold = TimeSpan.FromHours(8),
            SessionPauseThreshold = TimeSpan.FromMinutes(45),
        };

        var context = ContextOf(configuration);

        // Act & Assert
        HintOf(MessagesPerActiveDay, isGroup: false, context).Should().Contain("a day starts at 05:00");
        HintOf(Initiative, isGroup: false, context).Should().Contain("at least 8 h of silence");
        HintOf(Response, isGroup: false, context).Should().Contain("After a pause of 45 min or more");
    }

    [Fact]
    public void HintOf_SaysWhoTheOtherSideIs_PerScope()
    {
        // Arrange
        var context = ContextOf(new StatisticsConfiguration());

        // Act & Assert
        HintOf(AverageLength, isGroup: false, context).Should().EndWith("mine / theirs.");
        HintOf(AverageLength, isGroup: true, context).Should().EndWith("mine / everyone else's together.");
        HintOf(Response, isGroup: true, context).Should().Contain("mine / the typical member's");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Burstiness_IsTheRhythmCardsBurstinessWithinADay(bool isGroup)
    {
        // Act & Assert
        Get(Burstiness).Title.Should().Be("Burstiness within a day");
        HintOf(Burstiness, isGroup, ContextOf(new StatisticsConfiguration())).Should().Be(MetricHelp.Hint(MetricKey.Burstiness));
    }

    [Fact]
    public void HintOf_IsNull_ForAColumnItsTitleExplains() =>
        HintOf(Media, isGroup: false, ContextOf(new StatisticsConfiguration())).Should().BeNull();

    private static MetricHelpContext ContextOf(StatisticsConfiguration configuration) =>
        MetricHelpContext.Of(configuration, StatisticsSettings.Default);
}

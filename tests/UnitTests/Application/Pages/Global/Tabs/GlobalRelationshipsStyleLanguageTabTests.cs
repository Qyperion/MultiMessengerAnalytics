using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalRelationshipsStyleLanguageTabTests
{
    [Theory]
    [InlineData(300, true)]
    [InlineData(200, false)]
    public async Task StyleMirroring_NamesTheFloor_OnlyWhereItLeavesChatsOutThatBothSidesFilled(int floor, bool named)
    {
        // Arrange
        var result = new GlobalAnalysisResult(
            [Summaries.Chat("long", 900) with { OwnerPeerStyleSimilarity = 0.8 }, Summaries.Chat("short", 250) with { OwnerPeerStyleSimilarity = 0.9 }],
            new GlobalStatisticsOptions { MinMessagesPerLeague = floor });
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var markup = await host.RenderAsync(
            typeof(GlobalRelationshipsStyleLanguageTab), new Dictionary<string, object> { [nameof(GlobalTabBase.Result)] = result }, []);

        // Assert
        markup.Contains($"Chats under {floor} messages are left out.", StringComparison.Ordinal).Should().Be(named);
        markup.Contains(AppRoutes.DialogStatistics("short"), StringComparison.Ordinal).Should().Be(!named);
        markup.Should().Contain(AppRoutes.DialogStatistics("long"));
    }

    [Fact]
    public void LanguageSplit_DrawsTheRestInTheNeutralColor_NotAsOneMoreLanguage()
    {
        // Arrange — the summary keeps three languages; the last tenth of the text is in others.
        var owner = new ChatSummarySide { TextMessagesCount = 300, Languages = [new("Ukrainian", 0.6), new("Russian", 0.2), new("English", 0.1)] };
        var tab = TestCircuit.Inject(new Tab(Summaries.Result(Summaries.Chat("mixed", 300) with { Owner = owner })));

        // Act & Assert
        tab.Slices.Should().Equal("Ukrainian", "Russian", "English", DetectedLanguageRows.OtherName);
        tab.Colors.Should().Equal(UserColorsPalette.ColorAt(0), UserColorsPalette.ColorAt(1), UserColorsPalette.ColorAt(2), UserColorsPalette.Others);
    }

    private sealed class Tab : GlobalRelationshipsStyleLanguageTabComponent
    {
        public Tab(GlobalAnalysisResult result) => Result = result;

        public IEnumerable<string> Slices => LanguageSplitSlices.Select(slice => slice.Language);

        public IEnumerable<string> Colors => LanguageSplitOptions.Colors;
    }
}

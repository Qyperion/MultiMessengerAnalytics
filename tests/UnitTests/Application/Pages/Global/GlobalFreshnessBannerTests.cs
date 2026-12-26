using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global;

public class GlobalFreshnessBannerTests
{
    [Fact]
    public void WhichChats_NamesEachListsChats_InTheVerdictsOrder()
    {
        // Arrange
        var freshness = Freshness(("b", SummaryStaleness.NeedsDownload), ("a", SummaryStaleness.NeedsDownload),
            ("c", SummaryStaleness.NeedsRecompute), ("d", SummaryStaleness.Fresh));
        var names = new Dictionary<string, string> { ["a"] = "Ada", ["b"] = "Bob", ["c"] = "Cleo", ["d"] = "Dan" };

        // Act
        var (download, recompute) = new Banner().Show(freshness, names);

        // Assert
        download.Should().Equal("Bob", "Ada");
        recompute.Should().Equal("Cleo");
    }

    [Fact]
    public void WhichChats_AChatWithoutAName_ShowsItsId()
    {
        // Arrange
        var freshness = Freshness(("gone", SummaryStaleness.NeedsRecompute));

        // Act
        var (_, recompute) = new Banner().Show(freshness, new Dictionary<string, string>());

        // Assert
        recompute.Should().Equal("gone");
    }

    private static GlobalFreshness Freshness(params (string Id, SummaryStaleness Staleness)[] chats)
    {
        var stored = chats.Select(chat => new StoredChatSummary { Summary = Summaries.Chat(chat.Id) }).ToList();
        var verdicts = chats.ToDictionary(chat => chat.Id, chat => chat.Staleness);
        return GlobalFreshness.Compute(stored, new Dictionary<string, ScoutedSignal>(), SummaryBasis.Of(new(), TimeZoneInfo.Utc.Id),
            (summary, _, _, _, _) => verdicts[summary.DialogId]);
    }

    private sealed class Banner : GlobalFreshnessBannerComponent
    {
        public (IReadOnlyList<string> Download, IReadOnlyList<string> Recompute) Show(
            GlobalFreshness freshness, IReadOnlyDictionary<string, string> chatNames)
        {
            Freshness = freshness;
            ChatNames = chatNames;
            OnParametersSet();
            return (StaleDownloadNames, StaleRecomputeNames);
        }
    }
}

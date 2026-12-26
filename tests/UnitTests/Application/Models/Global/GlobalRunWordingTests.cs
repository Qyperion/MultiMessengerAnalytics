using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalRunWordingTests
{
    [Theory]
    [InlineData(ProviderCapabilities.RemoteHistory | ProviderCapabilities.LiveUpdates, true)]
    [InlineData(ProviderCapabilities.None, false)]
    public void Of_DownloadsOnlyForASessionWithARemoteHistory(ProviderCapabilities capabilities, bool downloads)
    {
        // Arrange
        var services = new CircuitServices { DataProvider = new FakeDataProvider { Capabilities = capabilities } };

        // Act & Assert
        GlobalRunWording.Of(services).Downloads.Should().Be(downloads);
    }

    [Fact]
    public void Of_BeforeTheProviderIsSet_Downloads()
    {
        // Act & Assert
        GlobalRunWording.Of(new CircuitServices()).Downloads.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, "downloaded", "downloads")]
    [InlineData(false, "read", "reads")]
    public void RunAndPickerSentences_SpeakOfDownloadingOrOfReading(bool downloads, string got, string gets)
    {
        // Arrange
        var capabilities = downloads ? ProviderCapabilities.RemoteHistory : ProviderCapabilities.None;
        var view = new RunView(capabilities);
        var section = new PickerSection(capabilities);

        // Act & Assert
        view.Summarized.Should().Be("Chats that got a new summary in this run.");
        view.Skipped.Should().Be($"Chats whose stored summary was still current — nothing was {got} or recomputed.");
        section.NotSummarized.Should().Be($"No summary stored yet — a run {gets} and summarizes this chat.");
    }

    [Theory]
    [InlineData(1, 0, "1 chat has new messages")]
    [InlineData(8, 0, "8 chats have new messages")]
    [InlineData(0, 1, "1 chat was summarized under previous settings")]
    [InlineData(8, 3, "8 chats have new messages · 3 chats were summarized under previous settings")]
    public void FreshnessSummary_IsOneLine_AgreeingEachVerb(int newMessages, int recompute, string expected)
    {
        // Act
        var summary = new GlobalRunWording(Downloads: true).FreshnessSummary(newMessages, recompute);

        // Assert
        summary.Should().Be(expected);
    }

    [Theory]
    [InlineData(1, "1 chat changed in the new export")]
    [InlineData(8, "8 chats changed in the new export")]
    public void FreshnessSummary_OfAnImport_SpeaksOfTheNewExport_NotOfNewMessages(int changed, string expected)
    {
        // Act & Assert
        new GlobalRunWording(Downloads: false).FreshnessSummary(changed, 0).Should().Be(expected);
    }

    private static ScopedAppState SessionWith(ProviderCapabilities capabilities)
    {
        var appState = new ScopedAppState();
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = capabilities };
        return appState;
    }

    private sealed class RunView : GlobalRunViewComponent
    {
        public RunView(ProviderCapabilities capabilities)
        {
            AppState = SessionWith(capabilities);
            Run = GlobalRuns.Of(1);
        }

        public string Summarized => SummarizedHint;

        public string Skipped => SkippedHint;
    }

    private sealed class PickerSection : GlobalPickerSectionComponent
    {
        public PickerSection(ProviderCapabilities capabilities) => AppState = SessionWith(capabilities);

        public string NotSummarized => SummaryStateTooltip(GlobalSummaryState.None);
    }
}

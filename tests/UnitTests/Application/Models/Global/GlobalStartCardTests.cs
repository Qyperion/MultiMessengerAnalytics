using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalStartCardTests
{
    private static readonly GlobalRunWording Downloads = new(Downloads: true);
    private static readonly GlobalRunWording Reads = new(Downloads: false);

    [Theory]
    [InlineData(false, false, GlobalStartStage.NotSummarized)]
    [InlineData(true, false, GlobalStartStage.Running)]
    [InlineData(true, true, GlobalStartStage.Running)]
    [InlineData(false, true, GlobalStartStage.Summarized)]
    public void StageOf_PutsARunningRunFirst_ThenWhetherAnyScopeHasSummaries(bool isRunning, bool hasSummaries, GlobalStartStage expected)
    {
        // Act & Assert
        GlobalStartCard.StageOf(isRunning, hasSummaries).Should().Be(expected);
    }

    [Theory]
    [InlineData(GlobalStartStage.NotSummarized, false, true)]
    [InlineData(GlobalStartStage.NotSummarized, true, false)]
    [InlineData(GlobalStartStage.Summarized, true, true)]
    [InlineData(GlobalStartStage.Running, true, true)]
    public void NotNow_HidesOnlyTheFirstRunCardOnHome(GlobalStartStage stage, bool dismissed, bool expected)
    {
        // Act & Assert
        GlobalStartCard.ShowsOnHome(stage, dismissed).Should().Be(expected);
    }

    [Fact]
    public void FirstRunFacts_WithAnEstimate_QuoteThePickersRange_AndPromiseChatsFromThisComputer()
    {
        // Act
        var facts = GlobalStartCard.FirstRunFacts(Downloads, cachesMessages: true, Taking(TimeSpan.FromMinutes(23)), "Telegram");

        // Assert
        facts.Select(fact => fact.Title).Should().Equal(
            "About 20–25 min for this account", "No need to wait here", "Then chats open from this computer");
        facts[0].Text.Should().Be("The first run downloads every chat you pick, and Telegram limits how fast messages can be downloaded.");
        facts[2].Text.Should().Contain("without downloading again").And.NotContain("instantly");
        facts.Should().OnlyContain(fact => fact.SettingsLink == null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(59)]
    public void FirstRunFacts_UnderAMinute_SayItWithoutARange(int seconds)
    {
        // Act
        var facts = GlobalStartCard.FirstRunFacts(Downloads, cachesMessages: true, Taking(TimeSpan.FromSeconds(seconds)), "Telegram");

        // Assert
        facts[0].Title.Should().Be("Under a minute for this account");
    }

    [Fact]
    public void FirstRunFacts_WhileMessagesAreCounted_GiveNoFigure_AndPutTheWaitDownToTheSessionsMessenger()
    {
        // Act
        var facts = GlobalStartCard.FirstRunFacts(Downloads, cachesMessages: true, estimate: null, "Signal");

        // Assert
        facts[0].Title.Should().Be("Counting messages…");
        facts[0].Text.Should().Contain("Signal limits how fast messages can be downloaded").And.NotContain("Telegram");
    }

    [Fact]
    public void FirstRunFacts_WithoutKeptMessages_WarnThatChatsDownloadAgain_AndLinkToSettings()
    {
        // Act
        var facts = GlobalStartCard.FirstRunFacts(Downloads, cachesMessages: false, Taking(TimeSpan.FromMinutes(5)), "Telegram");

        // Assert
        facts.Should().HaveCount(3);
        facts[2].Should().Match<GlobalStartFact>(fact =>
            fact.Title == "Keep downloaded data is off" && fact.SettingsLink == AppRoutes.Settings);
        facts.Select(fact => fact.Title).Should().NotContain("Then chats open from this computer");
    }

    [Fact]
    public void FirstRunFacts_OfAnImport_PromiseNoDownloadAndNoTime()
    {
        // Act
        var facts = GlobalStartCard.FirstRunFacts(Reads, cachesMessages: false, Taking(TimeSpan.FromMinutes(5)), "Signal");

        // Assert
        facts.Select(fact => fact.Title).Should().Equal("Nothing to download", "No need to wait here");
        facts.Should().OnlyContain(fact => fact.SettingsLink == null && !fact.Title.Contains("min") && !fact.Text.Contains("limits"));
    }

    [Fact]
    public void FirstRunEstimate_CoversEveryScopeWithoutSummaries()
    {
        // Arrange
        var appState = CountedSession();
        var inputs = GlobalPickerInputs.Defaults;

        // Act
        var both = GlobalStartCard.FirstRunEstimate(inputs, appState, [DialogKind.Private, DialogKind.Group]);
        var privateOnly = GlobalStartCard.FirstRunEstimate(inputs, appState, [DialogKind.Private]);

        // Assert
        both.Should().NotBeNull();
        privateOnly.Should().NotBeNull();
        both!.Value.EstimatedDuration.Should().BeGreaterThan(privateOnly!.Value.EstimatedDuration);
    }

    [Fact]
    public void FirstRunEstimate_IsUnknown_UntilTheInputsAreRead_AndWhileAChatIsCounted()
    {
        // Arrange
        var counted = CountedSession();
        var uncounted = CountedSession();
        uncounted.Dialogs = [.. uncounted.Dialogs!, new DtoDialog { Id = "3", Recipient = new DtoUser { Id = "3", FirstName = "Cid" } }];
        uncounted.IsScouting = true;

        // Act & Assert
        GlobalStartCard.FirstRunEstimate(null, counted, [DialogKind.Private]).Should().BeNull();
        GlobalStartCard.FirstRunEstimate(GlobalPickerInputs.Defaults, uncounted, [DialogKind.Private]).Should().BeNull();

        uncounted.IsScouting = false;
        GlobalStartCard.FirstRunEstimate(GlobalPickerInputs.Defaults, uncounted, [DialogKind.Private])!.Value.UncountedChats.Should().Be(1);
    }

    [Theory]
    [InlineData(23, "About 20–25 min for this account")]
    [InlineData(0, "The first run takes a while")]
    public void FirstRunFacts_WithChatsThatCouldNotBeCounted_SayItMayTakeLonger(int minutes, string title)
    {
        // Arrange
        var estimate = Taking(TimeSpan.FromMinutes(minutes)) with { UncountedChats = 2 };

        // Act
        var facts = GlobalStartCard.FirstRunFacts(Downloads, cachesMessages: true, estimate, "Telegram");

        // Assert
        facts[0].Title.Should().Be(title);
        facts[0].Text.Should().EndWith("can be downloaded. 2 chats could not be counted, so it may take longer.");
    }

    [Theory]
    [InlineData(110, 43, "110 private chats · 43 groups · as of 04.12.2026 23:46")]
    [InlineData(1, 0, "1 private chat · as of 04.12.2026 23:46")]
    [InlineData(0, 3, "3 groups · as of 04.12.2026 23:46")]
    public void CoverageLine_CountsEachScopeWithSummaries(int privateChats, int groups, string expected)
    {
        // Act & Assert
        GlobalStartCard.CoverageLine(privateChats, groups, "04.12.2026 23:46").Should().Be(expected);
    }

    private static GlobalDownloadEstimate Taking(TimeSpan duration) => new() { EstimatedDuration = duration };

    private static ScopedAppState CountedSession() => new()
    {
        User = new DtoUser { Id = TestPeople.OwnerId },
        Dialogs =
        [
            new DtoDialog { Id = "1", Recipient = new DtoUser { Id = "1", FirstName = "Ada" }, MessagesCount = 5_000 },
            new DtoDialog { Id = "2", Recipient = new DtoUser { Id = "2", FirstName = "Bob" }, MessagesCount = 300 },
        ],
        Chats = [new DtoChat { Id = "9", Title = "Team", MessagesCount = 8_000, MembersCount = 5 }],
    };
}

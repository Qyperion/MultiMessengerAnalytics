using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections;
using System.Globalization;
using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalGroupsScopeTests
{
    private static ChatSummary EmptyGroup(string id = "42") => new()
    {
        DialogId = id,
        DialogKind = DialogKind.Group,
        Name = id,
        LastMessageId = "0",
        SettingsHash = "hash",
        ParticipantsCount = 0,
        GroupGini = 0,
    };

    [Fact]
    public void EmptyGroup_FlowsThroughEveryView_AsEmptyStates_WithoutThrowing()
    {
        // Arrange
        var result = Summaries.Result(EmptyGroup());

        var chats = new GlobalChatsView(result, new GlobalChatNames(result));
        var aggregates = new GlobalAggregatesView(result, DialogKind.Group);
        var relationships = new GlobalRelationshipsView(result, DialogKind.Group);
        var records = new GlobalRecordsView(result, showCommonWords: false);

        // Act
        var overTime = new GlobalOverTimeView(result, DialogKind.Group, today: new DateOnly(2026, 5, 20));

        // Assert
        chats.Rows.Should().ContainSingle();
        chats.LifespanPoints.Should().BeEmpty();

        GlobalAggregatesView.HasMessages(result.All).Should().BeFalse();
        GlobalAggregatesView.MediaBuckets(result.All).Should().BeEmpty();

        relationships.HasLifecycle.Should().BeFalse();
        relationships.HasRecency.Should().BeFalse();
        relationships.HasQuietChats.Should().BeFalse();
        relationships.HasResponseData.Should().BeFalse();
        relationships.HasStyleMirroring.Should().BeFalse();
        relationships.HasLanguageMap.Should().BeFalse();

        records.HasAnyRecord.Should().BeFalse();

        overTime.HasActivity.Should().BeFalse();
        overTime.HasYearOverYear.Should().BeFalse();
    }

    [Fact]
    public void StyleMirroringLeague_IsHiddenInTheGroupsScope_BecauseGroupsCarryNoStyleSimilarity()
    {
        // Arrange & Act
        var group = EmptyGroup() with { All = new ChatSummarySide { MessagesCount = 100 }, OwnerPeerStyleSimilarity = null };

        // Assert
        new GlobalRelationshipsView(Summaries.Result(group), DialogKind.Group).HasStyleMirroring.Should().BeFalse();
    }

    // Service messages belong to neither side; the KPI must match the Me vs other members card and the split donut.
    [Fact]
    public void MyMessagesKpi_IsAShareOfMineAndTheOthers_LeavingServiceMessagesOut()
    {
        // Arrange
        var group = EmptyGroup() with
        {
            Owner = new ChatSummarySide { MessagesCount = 25 },
            Others = new ChatSummarySide { MessagesCount = 75 },
            All = new ChatSummarySide { MessagesCount = 120 },
            ParticipantsCount = 4,
        };
        var tab = TestCircuit.Inject(new GlobalOverviewTabComponent());
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Result))!.SetValue(tab, Summaries.Result(group));
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Scope))!.SetValue(tab, DialogKind.Group);

        // Act
        var myMessages = KpiValue(tab, "My messages");

        // Assert
        myMessages.Should().Be($"25 · {NumberFormat.PercentValue(25)}");
    }

    [Fact]
    public void TalkingSinceKpi_NamesTheDayTheFirstMessageFallsOn_NotTheClockDate()
    {
        // Arrange — 02:00 on 1 January 2018 still belongs to 31 December 2017 under the default 04:00 day start.
        var group = EmptyGroup() with
        {
            All = new ChatSummarySide { MessagesCount = 10 },
            FirstMessageDate = new DateTime(2018, 1, 1, 2, 0, 0),
            LastMessageDate = new DateTime(2018, 6, 1, 12, 0, 0),
        };
        var tab = TestCircuit.Inject(new GlobalOverviewTabComponent());
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Result))!.SetValue(tab, Summaries.Result(group));
        typeof(GlobalTabBase).GetProperty(nameof(GlobalTabBase.Scope))!.SetValue(tab, DialogKind.Group);

        // Act
        var talkingSince = KpiValue(tab, "Talking since");

        // Assert
        talkingSince.Should().Be(new DateTime(2017, 12, 31).ToString("d", CultureInfo.CurrentCulture));
    }

    private static string KpiValue(GlobalOverviewTabComponent tab, string title)
    {
        var kpis = (IEnumerable)typeof(GlobalOverviewTabComponent)
            .GetProperty("Kpis", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(tab)!;
        var kpi = kpis.Cast<object>().Single(card => (string)card.GetType().GetProperty("Title")!.GetValue(card)! == title);
        return (string)kpi.GetType().GetProperty("Value")!.GetValue(kpi)!;
    }
}

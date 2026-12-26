using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Net;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

/// <summary>An empty block of a period names the period: the rest of the history may well hold what it lacks.</summary>
public partial class PeriodEmptyTextsTests
{
    private static readonly ShownPeriod Shown = new(AnalysisPeriod.OfYear(2024), new DateOnly(2026, 10, 28));

    public static TheoryData<Type, string[]> TextsOfThePeriod { get; } = new()
    {
        {
            typeof(MemberDynamicsTab),
            [
                "No join, leave, or rename is recorded in 2024.",
                "No joins are recorded in 2024, so there are no newcomers to track.",
            ]
        },
        { typeof(MembersTab), ["No join, leave, or rename is recorded in 2024."] },
        {
            typeof(MemberProfileTab),
            [
                "This member replied to no one in 2024.",
                "No one replied to this member in 2024.",
                "This member shared no conversations with other members in 2024.",
            ]
        },
        { typeof(InteractionNetworkTab), ["No explicit replies between members in 2024 — the reply network needs reply-to links."] },
        { typeof(GroupCommunitiesTab), ["No explicit replies between members in 2024 — communities need reply-to links."] },
    };

    [Theory]
    [MemberData(nameof(TextsOfThePeriod))]
    public async Task ABlockEmptyInThePeriodAlone_NamesThePeriod(Type tab, string[] texts)
    {
        // Act
        var text = await RenderSliceAsync(tab);

        // Assert
        text.Should().ContainAll(texts);
        WordYet().IsMatch(text).Should().BeFalse("“yet” speaks of the whole history");
    }

    // The joins, the roster's too, and the replies stand in 2022; in 2024 each member writes alone, a month apart.
    private static DialogAnalysisResult History()
    {
        var joined = new DateTime(2022, 3, 2, 9, 0, 0, DateTimeKind.Utc);
        var alone = new DateTime(2024, 2, 2, 9, 0, 0, DateTimeKind.Utc);
        List<Message> messages =
        [
            TestMessages.Text("m1", "a", joined.AddDays(-1)),
            TestMessages.Service("s1", joined, new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["b"], ActorUserId = "a",
            }),
            TestMessages.Text("m2", "b", joined.AddMinutes(5), replyTo: "m1"),
            TestMessages.Text("m3", "a", joined.AddMinutes(6), replyTo: "m2"),
            TestMessages.Text("m4", "a", alone),
            TestMessages.Text("m5", "b", alone.AddMonths(1)),
        ];
        ChatMember[] roster = [new("a", null, null, ChatMemberRank.Creator), new("b", joined, "a", ChatMemberRank.Member)];
        return new DialogAnalysisResult(
            "g", "Group", messages, TestUsers.Named("a", "b"), new StatisticsConfiguration(), DialogKind.Group, roster);
    }

    private static async Task<string> RenderSliceAsync(Type tab)
    {
        var slice = await new PeriodSliceService().GetSliceAsync(
            History(), Shown.Period, Shown.Today, StatisticsSettings.Default, TestContext.Current.CancellationToken)
            ?? throw new InvalidOperationException("The period holds two messages.");

        await using var host = new TabRenderHost(new ScopedAppState());
        var markup = await host.RenderAsync(
            tab,
            new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = slice },
            [Cascade.Of(CascadeNames.ShownPeriod, Shown)]);
        return Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(markup, " ")), " ");
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+", RegexOptions.None, 1000)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\byet\b", RegexOptions.None, 1000)]
    private static partial Regex WordYet();
}

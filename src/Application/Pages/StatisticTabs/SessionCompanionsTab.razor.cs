using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class SessionCompanionsTabComponent : SessionTabBase, IGroupOnlyTab
{
    protected const string CompanionsHint =
        "Who tends to be in the same session. A closeness axis distinct from replies: two members can share a " +
        "conversation without answering each other directly.";

    protected SessionCoAttendanceStatistics CoAttendance => Statistics.SessionCoAttendance;

    protected bool HasCoAttendance => CoAttendance.Pairs.Count > 0;

    private string CompanionFocalId =>
        GetOrCompute(nameof(CompanionFocalId), () =>
            TopMembersByMessages(1).FirstOrDefault() is { } busiest ? ResolveMemberId(busiest) : string.Empty);
    protected string CompanionFocalName => ResolveUserName(CompanionFocalId);

    // A matrix can't fold a tail into "Others", so the tail is omitted and flagged in the caption.
    protected MemberMatrixModel CompanionMatrix => GetOrCompute(nameof(CompanionMatrix), () =>
        MemberMatrixModel.Of([.. TopMembersByMessages().Select(ResolveMemberId)], ResolveUserName, CoAttendance.SharedSessions));

    protected string? CompanionMatrixCaption => OmittedMembersCaption(CompanionMatrix, (shown, total) =>
        $"Showing the {shown} busiest members of {total}. The matrix is symmetric; the diagonal is omitted.");

    protected GroupBreakdown CompanionBreakdown => BuildBreakdown(
        nameof(CompanionBreakdown),
        rankMetric: user => CoAttendance.SharedSessions(CompanionFocalId, ResolveMemberId(user)),
        columns:
        [
            BreakdownColumn.PerMemberCount("Shared sessions",
                member => CoAttendance.SharedSessions(CompanionFocalId, ResolveMemberId(member)),
                hint: HintOf(MetricKey.CoAttendance)),
        ]);

    /// <summary>A pair has no direction: it comes once, whichever member stands first.</summary>
    protected IReadOnlyList<InteractionEdge> CompanionEdges => GetOrCompute(nameof(CompanionEdges), () =>
        (IReadOnlyList<InteractionEdge>)CoAttendance.Pairs
            .Select(pair => new InteractionEdge(pair.UserAId, pair.UserBId, pair.SharedSessions))
            .ToList());

    protected static string SharedSessionsText(int count) => NumberFormat.Quantity(count, "shared session");

    protected static readonly string CompanionNetworkReading = NetworkReading.Graph(
        "a line joins two members who spoke in the same sessions, thicker and darker for more of them. Hover a member to " +
        "keep only their lines.");

    protected static string CompanionChordReading(bool leavesMembersOut) => NetworkReading.Chord(
        $"as long as the sessions they shared with {(leavesMembersOut ? "the members shown" : "the others")} — a session " +
        "shared with two of them counts for each; a ribbon joins two members who spoke in the same sessions, as wide as " +
        "the sessions they shared, shaded from one member's color to the other's. Hover a member to keep only their ribbons.");

    protected string SessionParticipationCaption =>
        "Ranked by how many conversation sessions each member showed up in. Attendance % is that member's sessions over " +
        (SessionParticipation.HasOthers
            ? "the group total. A session counts for each member in it, so the folded Others row shows — in both."
            : "the group total.");

    protected GroupBreakdown SessionParticipation => BuildBreakdown(
        nameof(SessionParticipation),
        rankMetric: member => SessionsAttended(member),
        columns:
        [
            BreakdownColumn.PerMemberCount("Sessions attended", member => SessionsAttended(member)),
            BreakdownColumn.PerMember("Attendance %", member => AttendancePercent(member), NumberFormat.PercentValue),
            BreakdownColumn.Sum("Messages", member => member.CountStatistics.MessagesCount),
        ]);

    protected bool HasSessionParticipation => SessionStatistics.SessionsCount > 0 && SessionParticipation.HasRows;

    private int SessionsAttended(UserMessagesStatistics member) =>
        CoAttendance.SessionsAttendedByUserId.GetValueOrDefault(ResolveMemberId(member));

    private double AttendancePercent(UserMessagesStatistics member) =>
        SessionStatistics.SessionsCount > 0 ? 100.0 * SessionsAttended(member) / SessionStatistics.SessionsCount : 0;
}

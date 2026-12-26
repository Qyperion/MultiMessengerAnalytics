using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The facts a chat's or a channel's header lists as tags around its id; an empty one is left out.</summary>
public sealed record ConversationHeaderFacts(IReadOnlyList<string> BeforeId, IReadOnlyList<string> AfterId)
{
    public IReadOnlyList<string> Around(string conversationId) =>
        [.. BeforeId.Append($"ID {conversationId}").Concat(AfterId).Where(fact => fact.Length > 0)];

    /// <param name="shown">The period's slice, whose days the header names; null while it is computed, which names the
    /// history's.</param>
    /// <param name="headcount">A group's; null for a private chat and for a conversation without an analysis.</param>
    /// <param name="today">The day the chat's statistics stand on, from which a long silence after its last message
    /// counts.</param>
    public static ConversationHeaderFacts OfChat(
        DialogAnalysisResult? history, DialogAnalysisResult? shown, GroupHeadcount? headcount, DateOnly today) => new(
        [
            headcount?.Label ?? string.Empty,
            (shown ?? history) is { } analysis ? DaysOf(analysis.WholeDialogStatistics.DateStatistics, analysis.Configuration) : string.Empty,
            history is { Messages.Count: > 0 } whole
                ? LongSilence.HeaderFact(DateOnly.FromDateTime(whole.WholeDialogStatistics.DateStatistics.LastMessageDay), today) ?? string.Empty
                : string.Empty,
        ],
        history is { } wholeHistory ? [DayStartFactComponent.TextOf(wholeHistory.Configuration.DayBoundary)] : []);

    /// <param name="subscribers">Null where the provider counts no subscribers.</param>
    public static ConversationHeaderFacts OfChannel(ChannelAnalysisResult? statistics, string? username, int? subscribers) => new(
        [
            UsernameLabel.Of(username),
            subscribers is { } count ? NumberFormat.Quantity(count, "subscriber") : string.Empty,
            NumberFormat.Quantity(statistics?.Posts.Count ?? 0, "post"),
            statistics is { } analysis ? DaysOf(analysis.ChannelStatistics.DateStatistics, analysis.Configuration) : string.Empty,
        ],
        []);

    private static string DaysOf(DateStatistics dates, StatisticsConfiguration configuration) =>
        PeriodLabel.DayRange(dates.FirstMessageDate, dates.LastMessageDate, configuration.DayBoundary);
}

/// <summary>Members are the current roster, as the group list counts them; authors are everyone who ever wrote, so the two
/// differ by those who left and those who never posted.</summary>
/// <param name="Members">0 without a roster: the authors alone are not called members.</param>
public sealed record GroupHeadcount(int Members, int Authors)
{
    /// <param name="roster">Null where the provider keeps no member lists or gave none for this group.</param>
    public static GroupHeadcount Of(DialogAnalysisResult history, DtoChatRoster? roster) => new(
        roster is null ? 0 : MembersOf(roster),
        history.Users.Count(user => !string.IsNullOrEmpty(user.Id)));

    // A roster's users may also name those who wrote and left (Signal keeps their names so) or who invited a member and
    // left, so its participants count when listed.
    private static int MembersOf(DtoChatRoster roster) => roster.Participants.Count > 0 ? roster.Participants.Count : roster.Users.Count;

    /// <summary>The group's current members, by the rule its member count follows.</summary>
    public static IReadOnlySet<string> MemberIdsOf(DtoChatRoster roster) =>
        (roster.Participants.Count > 0
            ? roster.Participants.Select(participant => participant.UserId)
            : roster.Users.Select(user => user.Id?.Id))
        .OfType<string>()
        .Where(id => id.Length > 0)
        .ToHashSet(StringComparer.Ordinal);

    public string Label
    {
        get
        {
            if (Members == 0)
                return NumberFormat.Quantity(Authors, "active author");

            var members = NumberFormat.Quantity(Members, "member");
            return Members == Authors ? members : $"{members} · {NumberFormat.Quantity(Authors, "author")}";
        }
    }
}

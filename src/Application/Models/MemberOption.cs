using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record MemberOption(string Id, string Label)
{
    public static MemberOption WithMessages(RankedMember member) =>
        new(GroupPresentationContext.ResolveMemberId(member.Statistics), $"{member.Name} ({NumberFormat.Integer(member.Messages)})");

    /// <summary>The member a picker goes on showing: <paramref name="selectedId"/> while it is still an option other than
    /// <paramref name="otherThan"/>, else the first such option — the busiest, as options come ranked — which also
    /// replaces a selection a switch of chat left stale. With no such option the selection stays.</summary>
    public static string? KeptOrFirst(IReadOnlyList<MemberOption> options, string? selectedId, string? otherThan = null) =>
        options.Any(option => option.Id == selectedId && option.Id != otherThan)
            ? selectedId
            : options.FirstOrDefault(option => option.Id != otherThan)?.Id ?? selectedId;
}

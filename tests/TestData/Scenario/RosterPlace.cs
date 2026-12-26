namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>A member of a group as its member list shows them now.</summary>
/// <param name="JoinedAtUtc">Null for the group's creator.</param>
/// <param name="AddedBy">Null for one who created the group or joined by a link.</param>
public sealed record RosterPlace(Person Person, MemberRank Rank, DateTime? JoinedAtUtc, Person? AddedBy);

public enum MemberRank
{
    Member,
    Admin,
    Creator,
}

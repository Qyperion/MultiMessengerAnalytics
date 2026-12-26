using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>Who came into a group and who left it, written into its history as it happens and kept for the talks, which
/// hear only those in the group at the time, and for the member list.</summary>
internal sealed class GroupStory
{
    private readonly ChatWeaver _weaver;
    private readonly Dictionary<long, Stay> _stays = [];

    /// <param name="createdLocal">On the group's people's clock.</param>
    public GroupStory(ChatWeaver weaver, Person creator, DateTime createdLocal, string title, IReadOnlyList<Person> firstMembers)
    {
        _weaver = weaver;
        Creator = creator;
        CreatedUtc = KyivTime.ToUtc(createdLocal);
        _stays[creator.Id] = new Stay(creator, CreatedUtc, AddedBy: null, IsCreator: true);
        foreach (var member in firstMembers)
            _stays[member.Id] = new Stay(member, CreatedUtc, creator, IsCreator: false);

        weaver.Add(new GroupEvent(creator, CreatedUtc, GroupChange.Created) { Members = firstMembers, Title = title });
    }

    public Person Creator { get; }

    public DateTime CreatedUtc { get; }

    public void Added(Person by, DateTime local, params Person[] people)
    {
        var at = KyivTime.ToUtc(local);
        foreach (var person in people)
            _stays[person.Id] = new Stay(person, at, by, IsCreator: false);

        _weaver.Add(new GroupEvent(by, at, GroupChange.Added) { Members = people });
    }

    public void JoinedByLink(Person who, DateTime local)
    {
        var at = KyivTime.ToUtc(local);
        _stays[who.Id] = new Stay(who, at, AddedBy: null, IsCreator: false);
        _weaver.Add(new GroupEvent(who, at, GroupChange.JoinedByLink));
    }

    public void Left(Person who, DateTime local)
    {
        var at = KyivTime.ToUtc(local);
        _stays[who.Id] = _stays[who.Id] with { Until = at };
        _weaver.Add(new GroupEvent(who, at, GroupChange.Left));
    }

    public void Removed(Person by, DateTime local, Person who)
    {
        var at = KyivTime.ToUtc(local);
        _stays[who.Id] = _stays[who.Id] with { Until = at };
        _weaver.Add(new GroupEvent(by, at, GroupChange.Removed) { Members = [who] });
    }

    public void Renamed(Person by, DateTime local, string title) =>
        _weaver.Add(new GroupEvent(by, KyivTime.ToUtc(local), GroupChange.Renamed) { Title = title });

    /// <summary>Hands the stays to the weaver: call before its talks.</summary>
    public void Settle()
    {
        foreach (var stay in _stays.Values)
            _weaver.Present(stay.Person, stay.From, stay.Until);
    }

    /// <summary>Those in the group at its end, the creator first.</summary>
    public IReadOnlyList<RosterPlace> Roster(params Person[] admins) =>
    [
        .. _stays.Values
            .Where(stay => stay.Until == DateTime.MaxValue)
            .OrderByDescending(stay => stay.IsCreator)
            .ThenBy(stay => stay.From)
            .Select(stay => new RosterPlace(
                stay.Person,
                stay.IsCreator ? MemberRank.Creator : admins.Contains(stay.Person) ? MemberRank.Admin : MemberRank.Member,
                stay.IsCreator ? null : stay.From,
                stay.AddedBy)),
    ];

    private sealed record Stay(Person Person, DateTime From, Person? AddedBy, bool IsCreator)
    {
        public DateTime Until { get; init; } = DateTime.MaxValue;
    }
}

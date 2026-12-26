using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class SessionCoAttendanceStatistics
{
    /// <summary>Each pair appears once, with <see cref="CoAttendancePair.UserAId"/> ordinally first.</summary>
    public IReadOnlyList<CoAttendancePair> Pairs { get; } = [];

    /// <summary>Seeded with every roster id, so the lookup never misses one.</summary>
    public IReadOnlyDictionary<string, int> SessionsAttendedByUserId { get; }

    public IReadOnlyDictionary<string, IReadOnlyList<CompanionCount>> TopCompanionsByUserId { get; }

    private readonly IReadOnlyDictionary<(string LoId, string HiId), int> _sharedByPair;

    public SessionCoAttendanceStatistics(IReadOnlyList<DialogSession> sessions, IReadOnlyCollection<User> users)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(users);

        var participantIds = users.ToAttributableUserIdSet();

        var sessionsAttended = participantIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        SessionsAttendedByUserId = sessionsAttended;

        var sharedByPair = new Dictionary<(string LoId, string HiId), int>();
        _sharedByPair = sharedByPair;

        TopCompanionsByUserId = participantIds.ToDictionary(
            id => id, _ => (IReadOnlyList<CompanionCount>)[], StringComparer.Ordinal);

        if (sessions.IsEmpty() || participantIds.Count == 0)
            return;

        foreach (var session in sessions)
        {
            // Ordinally ordered so every pair key is already canonical.
            var speakers = session.Messages
                .Select(message => message.FromId)
                .Where(participantIds.Contains)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();

            foreach (var speaker in speakers)
                sessionsAttended[speaker]++;

            for (int i = 0; i < speakers.Count; i++)
                for (int j = i + 1; j < speakers.Count; j++)
                    sharedByPair.Increment((speakers[i], speakers[j]));
        }

        Pairs = sharedByPair
            .Select(entry => new CoAttendancePair(entry.Key.LoId, entry.Key.HiId, entry.Value))
            .OrderByDescending(pair => pair.SharedSessions)
            .ThenBy(pair => pair.UserAId, StringComparer.Ordinal)
            .ThenBy(pair => pair.UserBId, StringComparer.Ordinal)
            .ToList();

        TopCompanionsByUserId = BuildTopCompanions(participantIds, sharedByPair);
    }

    public int SharedSessions(string userId, string otherUserId)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(otherUserId)
            || string.Equals(userId, otherUserId, StringComparison.Ordinal))
            return 0;

        var key = string.CompareOrdinal(userId, otherUserId) <= 0 ? (userId, otherUserId) : (otherUserId, userId);
        return _sharedByPair.GetValueOrDefault(key);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<CompanionCount>> BuildTopCompanions(
        IReadOnlyCollection<string> participantIds, IReadOnlyDictionary<(string LoId, string HiId), int> sharedByPair)
    {
        var companions = participantIds.ToDictionary(id => id, _ => new List<CompanionCount>(), StringComparer.Ordinal);

        foreach (var entry in sharedByPair)
        {
            companions[entry.Key.LoId].Add(new CompanionCount(entry.Key.HiId, entry.Value));
            companions[entry.Key.HiId].Add(new CompanionCount(entry.Key.LoId, entry.Value));
        }

        return companions.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<CompanionCount>)entry.Value
                .OrderByDescending(companion => companion.SharedSessions)
                .ThenBy(companion => companion.UserId, StringComparer.Ordinal)
                .ToList(),
            StringComparer.Ordinal);
    }
}

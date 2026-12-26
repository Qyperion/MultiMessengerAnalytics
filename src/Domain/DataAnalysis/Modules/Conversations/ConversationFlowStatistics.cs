using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class ConversationFlowStatistics
{
    public int AnalyzedTransitionsCount { get; }
    public string? FirstStarterUserId { get; }
    public string? LastCloserUserId { get; }

    /// <summary>Most-reviving first.</summary>
    public IReadOnlyList<ConversationRoleResult> UsersResults { get; } = [];

    public IReadOnlyDictionary<string, ConversationRoleResult> ResultByUserId { get; }
        = new Dictionary<string, ConversationRoleResult>();

    public ConversationFlowStatistics(IReadOnlyList<DialogSession> sessions, IReadOnlyCollection<User> users)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(users);

        if (sessions.IsEmpty())
            return;

        FirstStarterUserId = sessions[0].StarterUserId;
        LastCloserUserId = sessions[^1].CloserUserId;

        if (sessions.Count < 2)
            return;

        var killers = new Dictionary<string, int>();
        var revivers = new Dictionary<string, int>();

        for (int i = 0; i < sessions.Count - 1; i++)
        {
            killers.Increment(sessions[i].CloserUserId);
            revivers.Increment(sessions[i + 1].StarterUserId);
        }

        AnalyzedTransitionsCount = sessions.Count - 1;

        UsersResults = users
            .Select(user =>
            {
                var k = killers.GetValueOrDefault(user.Id);
                var r = revivers.GetValueOrDefault(user.Id);
                return new ConversationRoleResult
                {
                    UserId = user.Id,
                    Username = user.FullName,
                    KillerCount = k,
                    ReviverCount = r,
                    NetReviverScore = r - k
                };
            })
            .OrderByDescending(r => r.NetReviverScore)
            .ToList();

        ResultByUserId = UsersResults.ToDictionary(r => r.UserId);
    }
}

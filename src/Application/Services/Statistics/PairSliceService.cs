using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Services.Statistics;

/// <summary>Re-runs a group's analysis over two members as Private, so the private tabs show the pair: what the two
/// replied to anyone else counts there as no reply.</summary>
public sealed class PairSliceService
{
    // Each slice embeds the pair's full message list, so the cache only makes flipping back to a recent pair instant.
    private const int CacheCapacity = 6;

    private readonly SliceCache _cache = new(CacheCapacity);

    /// <summary>Null when the pair never wrote in the loaded history.</summary>
    public Task<DialogAnalysisResult?> GetPairSliceAsync(
        DialogAnalysisResult source, string userIdA, string userIdB,
        StatisticsSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(settings);

        return _cache.GetOrBuildAsync(
            BuildCacheKey(source, userIdA, userIdB, settings),
            () => BuildPairSlice(source, userIdA, userIdB, settings, cancellationToken),
            cancellationToken);
    }

    /// <summary>Null when neither member wrote: the domain rejects an empty corpus.</summary>
    public static DialogAnalysisResult? BuildPairSlice(
        DialogAnalysisResult source, string userIdA, string userIdB,
        StatisticsSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(settings);

        // Service messages carry an empty FromId, so they drop out here.
        var messages = PairMessages.Of(source.Messages, userIdA, userIdB);
        if (messages.Count == 0)
            return null;

        var users = source.Users.Where(user => user.Id == userIdA || user.Id == userIdB).ToList();

        return new DialogAnalysisResult(
            $"{source.TargetDialogId}:{PairKey(userIdA, userIdB)}",
            BuildPairTitle(users, userIdA, userIdB),
            messages, users,
            settings.ToConfiguration().WithSourceOf(source.Configuration), DialogKind.Private,
            participantOrder: source.Users.Select(user => user.Id).ToList(),
            pollParticipants: source.Polls.Participants,
            cancellationToken: cancellationToken);
    }

    private static string PairKey(string userIdA, string userIdB) =>
        string.CompareOrdinal(userIdA, userIdB) <= 0 ? $"{userIdA}|{userIdB}" : $"{userIdB}|{userIdA}";

    private static string BuildPairTitle(IReadOnlyList<User> users, string userIdA, string userIdB)
    {
        var nameA = MemberDisplayName.Of(users.FirstOrDefault(user => user.Id == userIdA)?.FullName ?? userIdA, userIdA);
        var nameB = MemberDisplayName.Of(users.FirstOrDefault(user => user.Id == userIdB)?.FullName ?? userIdB, userIdB);
        return $"{nameA} ⇄ {nameB}";
    }

    // The source's own id tells apart two analyses of one dialog: a reload, or a period slice keeping the dialog's id.
    private static string BuildCacheKey(
        DialogAnalysisResult source, string userIdA, string userIdB, StatisticsSettings settings) =>
        SliceCache.KeyOf(source.Id, PairKey(userIdA, userIdB), settings.Serialize());
}

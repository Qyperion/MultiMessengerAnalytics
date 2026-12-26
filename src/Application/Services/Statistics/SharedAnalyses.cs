using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Application.Services.Statistics;

/// <summary>One analysis of a chat for every visitor who opens it: the host whose visitors all see one account under one
/// set of settings registers it, so it holds no more than that account's chats. An analysis is immutable, so circuits
/// share it as it is.</summary>
public sealed class SharedAnalyses
{
    private readonly ConcurrentDictionary<AnalysisKey, Lazy<object>> _analyses = new();

    internal int Count => _analyses.Count;

    /// <summary>Those who ask while it is computed wait for the same one. A failure is not kept.</summary>
    public TAnalysis GetOrCompute<TAnalysis>(AnalysisKey key, Func<TAnalysis> compute) where TAnalysis : class
    {
        var analysis = _analyses.GetOrAdd(key, _ => new Lazy<object>(compute));
        try
        {
            return (TAnalysis)analysis.Value;
        }
        catch
        {
            _analyses.TryRemove(KeyValuePair.Create(key, analysis));
            throw;
        }
    }
}

/// <summary>What an analysis is computed from: another message, setting or zone makes another one.</summary>
/// <param name="ZonesKey">The zones the messages were assembled in.</param>
public sealed record AnalysisKey(
    DialogId ResidencyKey, int MessagesCount, string? LastMessageId, StatisticsConfiguration Configuration, string ZonesKey);

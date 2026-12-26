using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;

public sealed class ForwardStatistics
{
    private const string HiddenSourceName = "Hidden source";

    public int TotalForwardedCount { get; }

    public int WithSourceInfoCount { get; }

    public IReadOnlyList<ForwardSource> TopSources { get; } = [];

    /// <summary>Null when the source keeps no original dates, or no forward here has one.</summary>
    public ForwardAgeStatistics? Age { get; }

    /// <summary>Text folds under <see cref="MediaType.None"/>.</summary>
    public IReadOnlyList<ForwardContentSlice> ContentMix { get; } = [];

    public bool HasForwards => TotalForwardedCount > 0;

    /// <param name="knowsOriginalDates">Whether the source keeps the date a forwarded message was first sent.</param>
    public ForwardStatistics(IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users, bool knowsOriginalDates = true)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(users);

        var forwarded = messages.Where(m => m.IsForwarded).ToList();
        TotalForwardedCount = forwarded.Count;
        if (forwarded.Count == 0)
            return;

        var withInfo = forwarded
            .Select(m => m.ForwardInfo is { } info ? new ForwardedMessage(m, info) : null)
            .OfType<ForwardedMessage>()
            .ToList();
        WithSourceInfoCount = withInfo.Count;

        TopSources = BuildTopSources(withInfo, users.ToUserById());
        Age = knowsOriginalDates ? BuildAge(withInfo) : null;
        ContentMix = BuildContentMix(forwarded);
    }

    private sealed record ForwardedMessage(Message Message, ForwardInfo Info);

    private static IReadOnlyList<ForwardSource> BuildTopSources(
        IReadOnlyList<ForwardedMessage> withInfo, IReadOnlyDictionary<string, User> participantsById)
    {
        var groups = new Dictionary<string, (string Name, bool IsHidden, string UserId, int Count)>(StringComparer.Ordinal);

        foreach (var (_, info) in withInfo)
        {
            string key;
            string name;
            bool isHidden = false;
            string userId = string.Empty;

            if (!string.IsNullOrEmpty(info.SourceUserId) && participantsById.TryGetValue(info.SourceUserId, out var participant))
            {
                key = ForwardSourceKey.Account(info.SourceUserId);
                name = participant.FullName;
                userId = info.SourceUserId;
            }
            else if (!string.IsNullOrEmpty(info.SourceName))
            {
                key = ForwardSourceKey.Of(info.SourceUserId, info.SourceName);
                name = info.SourceName;
                // A person outside the chat keeps their account, so a forward of theirs can be traced to their own chat.
                userId = info.SourceUserId;
            }
            else
            {
                key = ForwardSourceKey.Hidden;
                name = HiddenSourceName;
                isHidden = true;
            }

            var current = groups.GetValueOrDefault(key);
            groups[key] = (name, isHidden, userId, current.Count + 1);
        }

        return groups.Values
            .Select(g => new ForwardSource(g.Name, g.Count, g.IsHidden, g.UserId))
            .OrderByDescending(s => s.Count)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static ForwardAgeStatistics? BuildAge(IReadOnlyList<ForwardedMessage> withInfo)
    {
        var ages = new List<double>();
        int clockSkew = 0;
        int sameDay = 0, week = 0, month = 0, older = 0;

        foreach (var (message, info) in withInfo)
        {
            var original = info.OriginalDate;
            if (original == default)
                continue;

            double days = (message.Date - original).TotalDays;
            if (days < 0)
            {
                clockSkew++;
                days = 0;
            }

            ages.Add(days);

            if (days < StatisticsConstants.Forwards.SameDayUnderDays)
                sameDay++;
            else if (days < StatisticsConstants.Forwards.WeekUnderDays)
                week++;
            else if (days < StatisticsConstants.Forwards.MonthUnderDays)
                month++;
            else
                older++;
        }

        if (ages.Count == 0)
            return null;

        var buckets = new List<ForwardAgeBucket>
        {
            new(ForwardAgeCategory.SameDay, sameDay),
            new(ForwardAgeCategory.Week, week),
            new(ForwardAgeCategory.Month, month),
            new(ForwardAgeCategory.Older, older),
        };

        return new ForwardAgeStatistics(buckets, ages.Median(days => days), clockSkew);
    }

    private static IReadOnlyList<ForwardContentSlice> BuildContentMix(IReadOnlyList<Message> forwarded) =>
        forwarded
            .GroupBy(m => m.Media.Type)
            .Select(g => new ForwardContentSlice(g.Key, g.Count()))
            .OrderByDescending(slice => slice.Count)
            .ThenBy(slice => slice.Type)
            .ToList();
}

/// <param name="SourceUserId">The account of a person the forward names, a member of the chat or not; empty for a
/// channel, a hidden author or a source that keeps no accounts.</param>
public sealed record ForwardSource(string Name, int Count, bool IsHidden, string SourceUserId);

/// <summary>Bounded by <see cref="StatisticsConstants.Forwards"/>.</summary>
public enum ForwardAgeCategory
{
    SameDay,
    Week,
    Month,
    Older,
}

public sealed record ForwardAgeBucket(ForwardAgeCategory Category, int Count);

/// <param name="ClockSkewCount">Forwards whose original date is after the message date: clamped to age zero, tallied here.</param>
public sealed record ForwardAgeStatistics(IReadOnlyList<ForwardAgeBucket> Buckets, double MedianDays, int ClockSkewCount);

public sealed record ForwardContentSlice(MediaType Type, int Count);

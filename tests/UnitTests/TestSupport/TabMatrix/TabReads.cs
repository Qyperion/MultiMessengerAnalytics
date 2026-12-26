using MultiMessengerAnalytics.Application.Pages;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.UnitTests.Application.Guards;

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

/// <summary>The kinds of data a tab reads or asks about, in its own markup and code or in a component it holds: what
/// <see cref="SourceDataGuardTests"/> takes for a read, the analysis modules that are null without their kind, and the
/// channel's reaction totals, which that guard does not list.</summary>
internal static partial class TabReads
{
    private static readonly IReadOnlyList<(SourceData Kind, Regex Read)> NullableModules =
    [
        (SourceData.ReplyLinks, new(@"\b(?:ReplyStatistics|Replies)\b", RegexOptions.None, TimeSpan.FromSeconds(1))),
        (SourceData.Edits, new(@"\b(?:EditStatistics|Edits)\b", RegexOptions.None, TimeSpan.FromSeconds(1))),
        (SourceData.Forwards, new(@"\bForwards\b", RegexOptions.None, TimeSpan.FromSeconds(1))),
        (SourceData.Reactions, new(@"\b(?:TotalReactions|ReactionsByEmoji)\b", RegexOptions.None, TimeSpan.FromSeconds(1))),
    ];

    /// <summary>The bases every tab of a page derives from: they say how a tab asks, and read no kind themselves.</summary>
    private static readonly HashSet<string> PageTabBases =
    [
        nameof(AnalysisTabBase), nameof(StatisticsTabBase), nameof(ChannelTabBase), nameof(GlobalTabBase),
    ];

    /// <summary>A component by its name with its markup and code-behind, and a tab base by its class's name.</summary>
    private static readonly Lazy<ILookup<string, SourceFile>> FilesByName = new(() => SourceScan.Repository
        .Where(file => file.IsApplication && (file.IsRazor || file.RelativePath.EndsWith(".cs", StringComparison.Ordinal)))
        .ToLookup(file => Path.GetFileNameWithoutExtension(file.IsCodeBehind || file.IsRazor ? file.ComponentPath : file.RelativePath), StringComparer.Ordinal));

    private static readonly ConcurrentDictionary<Type, SourceData> Cache = new();

    public static SourceData Of(Type tab) => Cache.GetOrAdd(tab, Collect);

    private static SourceData Collect(Type tab)
    {
        var read = SourceData.None;
        HashSet<string> seen = [tab.Name];
        Queue<string> pending = new([tab.Name]);
        while (pending.TryDequeue(out var component))
        {
            var lines = FilesByName.Value[component]
                .SelectMany(file => file.Code)
                .Where(line => !line.TrimStart().StartsWith("using ", StringComparison.Ordinal)
                               && !line.TrimStart().StartsWith("@using ", StringComparison.Ordinal))
                .ToList();

            foreach (var rule in SourceDataGuardTests.Rules)
                if (rule.FirstRead(lines) is not null || rule.IsAskedIn(lines))
                    read |= rule.Kind;

            foreach (var (kind, module) in NullableModules)
                if (lines.Any(module.IsMatch))
                    read |= kind;

            foreach (var held in lines.SelectMany(line => HeldOrBase().Matches(line)).Select(match => match.Groups["name"].Value))
                if (!PageTabBases.Contains(held) && FilesByName.Value.Contains(held) && seen.Add(held))
                    pending.Enqueue(held);
        }

        return read;
    }

    [GeneratedRegex(@"<(?<name>[A-Z]\w*)|typeof\((?<name>[A-Z]\w*)\)|\bclass \w+(?:<[^>]*>)?(?:\([^)]*\))?\s*:\s*(?<name>[A-Z]\w*)|@inherits (?<name>[A-Z]\w*)", RegexOptions.None, 1000)]
    private static partial Regex HeldOrBase();
}

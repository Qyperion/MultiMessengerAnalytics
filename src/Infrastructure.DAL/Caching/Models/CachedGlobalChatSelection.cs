using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

/// <summary>Holds only deviations from the default, so a chat added after the last save still follows it.</summary>
[ProtoContract(SkipConstructor = true)]
public record CachedGlobalChatSelection
{
    // Rows saved earlier hold a version under number 1, so no other field may take it.
    [ProtoMember(2)] public List<CachedGlobalSelectionOverride> Overrides { get; set; } = [];

    public static CachedGlobalChatSelection FromOverrides(IReadOnlyList<GlobalSelectionOverride> overrides) => new()
    {
        Overrides = [.. overrides.Select(o => new CachedGlobalSelectionOverride
        {
            Kind = o.Kind,
            DialogId = o.DialogId,
            Included = o.Included,
        })],
    };

    public IReadOnlyList<GlobalSelectionOverride> ToOverrides() =>
        [.. (Overrides ?? []).Select(o => new GlobalSelectionOverride
        {
            Kind = o.Kind,
            DialogId = o.DialogId,
            Included = o.Included,
        })];
}

[ProtoContract(SkipConstructor = true)]
public record CachedGlobalSelectionOverride
{
    [ProtoMember(1)] public DialogKind Kind { get; set; }
    [ProtoMember(2)] public string DialogId { get; set; } = string.Empty;
    [ProtoMember(3)] public bool Included { get; set; }
}

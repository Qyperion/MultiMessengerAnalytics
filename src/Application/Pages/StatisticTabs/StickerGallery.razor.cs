using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <param name="MemberId">Null for the whole chat.</param>
public sealed record StickerColumn(
    string Title, string? MemberId, string? Color, IReadOnlyList<StickerPackRow> Packs, IReadOnlyList<StickerUse> Stickers);

/// <param name="Meta">The pack's share of the column's stickers and how many of its stickers were sent.</param>
/// <param name="BarWidth">A CSS width against the column's most sent pack.</param>
public sealed record StickerPackRow(long SetId, long AccessHash, StickerUse Cover, int Count, string Meta, string BarWidth);

/// <summary>The shown stickers and packs, drawn and named by the provider one at a time.</summary>
public class StickerGalleryComponent : BasicComponent, IDisposable
{
    [Parameter, EditorRequired] public IReadOnlyList<StickerColumn> Columns { get; set; } = [];

    [Parameter, EditorRequired] public ConversationKind Kind { get; set; }

    [Parameter, EditorRequired] public string ConversationId { get; set; } = string.Empty;

    // default!: set by the framework before the first render.
    [Inject] protected StickerArt Art { get; set; } = default!;

    private readonly Dictionary<long, string?> _pictures = [];
    private readonly Dictionary<long, string?> _packTitles = [];
    private bool _loading;
    private bool _disposed;

    protected string ColumnsClass => Columns.Count == 1 ? "sticker-columns sticker-columns--single" : "sticker-columns";

    protected string? PictureOf(StickerUse sticker) => _pictures.GetValueOrDefault(sticker.StickerId);

    protected string? PackTitleOf(long? setId) => setId is { } id ? _packTitles.GetValueOrDefault(id) : null;

    protected string TooltipOf(StickerUse sticker) =>
        PackTitleOf(sticker.SetId) is { } pack ? $"{sticker.AltEmoji} · {pack}" : sticker.AltEmoji;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (Art.IsOffered && !_loading && (MissingPacks().Count > 0 || MissingStickers().Count > 0))
            _ = LoadAsync();
    }

    private List<StickerPackRow> MissingPacks() =>
        Columns.SelectMany(column => column.Packs)
            .DistinctBy(pack => pack.SetId)
            .Where(pack => !_packTitles.ContainsKey(pack.SetId))
            .ToList();

    private List<StickerUse> MissingStickers() =>
        Columns.SelectMany(column => column.Packs.Select(pack => pack.Cover).Concat(column.Stickers))
            .DistinctBy(sticker => sticker.StickerId)
            .Where(sticker => !_pictures.ContainsKey(sticker.StickerId))
            .ToList();

    private async Task LoadAsync()
    {
        _loading = true;
        try
        {
            foreach (var pack in MissingPacks())
            {
                if (_disposed)
                    return;

                _packTitles[pack.SetId] = await Art.PackTitleOf(pack.SetId, pack.AccessHash);
            }

            await StateHasChangedSafeAsync();

            foreach (var sticker in MissingStickers())
            {
                if (_disposed)
                    return;

                _pictures[sticker.StickerId] = await Art.PictureOf(
                    sticker.StickerId, new MessagePlace(Kind, ConversationId, sticker.LatestMessageId));
                await StateHasChangedSafeAsync();
            }
        }
        finally
        {
            _loading = false;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}

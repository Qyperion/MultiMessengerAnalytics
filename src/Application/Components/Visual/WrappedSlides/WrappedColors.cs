using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public static class WrappedColors
{
    public const string Owner = "var(--wr-me)";
    public const string Partner = "var(--wr-them)";
    public const string Peak = "var(--wr-peak)";
    public const string Group = "var(--wr-group)";
    public const string Faint = "var(--wr-faint)";

    private const string OnFill = "var(--wr-on-fill)";

    // Hue of --wr-group; an owner's color closer than this blurs with the group's where the two stand side by side.
    private const double GroupHue = 270;
    private const double MinHueDistanceFromGroup = 40;
    private const string GroupBesidePurpleOwner = "var(--wr-group-cool)";

    // The palette is picked for white cards. On the dark canvas these four fall under 3:1, the least a large word or a bar
    // needs, so the deck draws them lighter; the two purples part into different shades.
    private static readonly FrozenDictionary<string, string> LighterOnTheCanvas = new Dictionary<string, string>
    {
        [AntPresetColors.GeekBlue6] = AntPresetColors.GeekBlue5,
        [AntPresetColors.Purple6] = AntPresetColors.Purple5,
        [AntPresetColors.Purple7] = AntPresetColors.Purple4,
        [AntPresetColors.Magenta7] = AntPresetColors.Magenta5,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static string? PageClassOf(DialogKind kind) => kind == DialogKind.Group ? "wrapped-page--group" : null;

    /// <param name="data">Null until the year is built.</param>
    public static string PageStyleOf(WrappedYearData? data)
    {
        // In a group the owner wears their group color: the palette's owner blue may belong to another member.
        var owner = UserColorsPalette.Primary;
        string? group = null;
        if (data is not null && data.MemberColors.TryGetValue(data.Owner.UserId, out var color))
        {
            owner = color;
            group = GroupColorBeside(color);
        }

        var style = $"--wr-me: {owner}; --wr-them: {UserColorsPalette.Secondary};";
        return group is null ? style : $"{style} --wr-group: {group};";
    }

    public static string Of(WrappedYearData data, string userId) =>
        data.MemberColors.TryGetValue(userId, out var color) ? color
        : userId == data.Owner.UserId ? Owner
        : data.Partner is { } partner && userId == partner.UserId ? Partner
        : Peak;

    public static string TextOn(string fill) => fill.StartsWith('#') ? BarLabel.ColorOn(fill) : OnFill;

    /// <summary>Folded members are left out to take the peak's; a folded owner takes the first free palette color,
    /// since the deck draws the owner on every slide. A color too dark for the canvas takes a lighter shade.</summary>
    public static IReadOnlyDictionary<string, string> DeckColorsOf(IReadOnlyDictionary<string, string> colorMap, string ownerId)
    {
        var colors = colorMap
            .Where(entry => entry.Value != UserColorsPalette.Others)
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        if (!colors.ContainsKey(ownerId))
            colors[ownerId] = UserColorsPalette.Series.FirstOrDefault(color => !colors.ContainsValue(color)) ?? UserColorsPalette.Others;

        return colors.ToDictionary(
            entry => entry.Key, entry => LighterOnTheCanvas.GetValueOrDefault(entry.Value, entry.Value), StringComparer.Ordinal);
    }

    /// <summary>Grey blue beside a purple owner, who keeps their own color; null keeps the lilac.</summary>
    public static string? GroupColorBeside(string ownerColor)
    {
        if (!HexColor.TryParse(ownerColor, out var color) || color.Hue is not { } hue)
            return null;

        double distance = Math.Abs(hue - GroupHue);
        return Math.Min(distance, 360 - distance) < MinHueDistanceFromGroup ? GroupBesidePurpleOwner : null;
    }
}

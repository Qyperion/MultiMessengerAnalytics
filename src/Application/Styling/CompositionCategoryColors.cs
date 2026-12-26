using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Plain text and the rest wear the neutrals, so the rarer kinds stand out against them.</summary>
public static class CompositionCategoryColors
{
    public static IReadOnlyDictionary<MessageCompositionCategory, string> ByCategory { get; } = new Dictionary<MessageCompositionCategory, string>
    {
        [MessageCompositionCategory.Call] = AntPresetColors.Cyan6,
        [MessageCompositionCategory.VoiceVideo] = AntPresetColors.Purple6,
        [MessageCompositionCategory.Media] = AntPresetColors.Magenta6,
        [MessageCompositionCategory.Forwarded] = AntPresetColors.Orange6,
        [MessageCompositionCategory.Link] = AntPresetColors.Blue6,
        [MessageCompositionCategory.EmojiOnly] = AntPresetColors.Yellow6,
        [MessageCompositionCategory.MicroText] = AntPresetColors.Lime6,
        [MessageCompositionCategory.LongText] = AntPresetColors.Green6,
        [MessageCompositionCategory.NormalText] = AntPresetColors.Gray7,
        [MessageCompositionCategory.Other] = AntPresetColors.Gray6,
    };
}

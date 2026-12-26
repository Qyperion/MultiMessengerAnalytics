using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

namespace MultiMessengerAnalytics.Application.Styling;

public static class ReactionKindColors
{
    public static string Of(ReactionKind kind) => kind switch
    {
        ReactionKind.Laugh => AntPresetColors.Gold6,
        ReactionKind.Love => AntPresetColors.Magenta6,
        ReactionKind.Agreement => AntPresetColors.Blue6,
        ReactionKind.Delight => AntPresetColors.Green6,
        ReactionKind.Sadness => AntPresetColors.Cyan7,
        ReactionKind.Anger => AntPresetColors.Red6,
        ReactionKind.Surprise => AntPresetColors.Purple5,
        ReactionKind.Custom => AntPresetColors.Gray8,
        _ => AntPresetColors.Gray6,
    };
}

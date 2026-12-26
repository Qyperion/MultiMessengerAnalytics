using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

namespace MultiMessengerAnalytics.Application.Models;

public static class ReactionKindText
{
    public static string Name(ReactionKind kind) => kind switch
    {
        ReactionKind.Custom => "Custom emoji",
        _ => kind.ToString(),
    };

    public static string Lists { get; } = string.Join(" · ", ReactionKinds.All.Select(kind => kind switch
    {
        ReactionKind.Other => "Other: any emoji not listed here",
        ReactionKind.Custom => "Custom emoji: one without a standard glyph",
        _ => $"{Name(kind)}: {string.Join(" ", ReactionKinds.EmojiOf(kind))}",
    })) + ".";

    public static string Grouping { get; } =
        $"Each emoji counts toward one kind by the feeling it shows, such as {Example(ReactionKind.Laugh)}, " +
        $"{Example(ReactionKind.Love)} or {Example(ReactionKind.Agreement)}; Other is any emoji outside the lists, " +
        "Custom emoji one without a standard glyph.";

    private static string Example(ReactionKind kind) => $"{ReactionKinds.EmojiOf(kind)[0]} {Name(kind)}";
}

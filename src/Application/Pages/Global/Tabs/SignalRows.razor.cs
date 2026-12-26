using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class SignalRowsComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<SignalSentence> Sentences { get; set; } = [];

    public static Icon IconOf(ChatSignalKind kind) => kind switch
    {
        ChatSignalKind.Quiet => Fas.HourglassHalf,
        ChatSignalKind.Cooling => Fas.ArrowTrendDown,
        ChatSignalKind.Busier => Fas.ArrowTrendUp,
        ChatSignalKind.Returned => Fas.Undo,
        ChatSignalKind.Newcomer => Fas.Seedling,
        ChatSignalKind.Streak => Fas.Fire,
        ChatSignalKind.Milestone => Fas.FlagCheckered,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No icon for this kind."),
    };
}

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A poll's options with their votes; the account owner's own choices are marked.</summary>
public class PollOptionsComponent : ComponentBase
{
    protected const string OwnerChoiceMark = "✓ ";

    // default!: the caller always supplies it.
    [Parameter, EditorRequired] public Poll Poll { get; set; } = default!;

    protected IReadOnlyList<PollOptionBar> Bars { get; private set; } = [];

    private Poll? _drawn;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_drawn, Poll))
            return;

        _drawn = Poll;
        Bars = PollOptionBars.Of(Poll);
    }

    protected static string FillClassOf(PollOptionBar option) =>
        option.IsOwnerChoice ? "poll-option__fill poll-option__fill--own" : "poll-option__fill";
}

using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ConversationCountCellComponent : ComponentBase
{
    [Parameter] public int? Count { get; set; }

    [Parameter] public bool IsCached { get; set; }

    [Parameter] public bool IsCounting { get; set; }
}

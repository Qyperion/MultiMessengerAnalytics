using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class RosterBadgesComponent : ComponentBase
{
    [Parameter] public ChatMemberRank Rank { get; set; }

    [Parameter] public bool IsBot { get; set; }
}

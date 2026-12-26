using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <param name="Meta">When it was asked, by whom and how many voted.</param>
/// <param name="Target">Null where the poll's message is not among the shown ones.</param>
public sealed record PollBlock(string MessageId, Poll Poll, string Meta, ConversationTarget? Target);

/// <summary>Polls one under another in two columns, each drawn as a poll: the question over its options.</summary>
public class PollBlocksComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<PollBlock> Polls { get; set; } = [];

    [Parameter] public EventCallback<ConversationTarget> OnShow { get; set; }
}

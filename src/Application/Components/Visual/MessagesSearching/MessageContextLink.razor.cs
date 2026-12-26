using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Messages;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class MessageContextLinkComponent : ComponentBase
{
    public const string ShowInChatText = "Show in chat";
    public const string ShowInChannelText = "Show in channel";

    [Parameter, EditorRequired] public string Text { get; set; } = string.Empty;

    [Parameter] public EventCallback OnClick { get; set; }

    public static RenderFragment? For(object receiver, ConversationTarget? target, string text, Func<ConversationTarget, Task> open)
    {
        if (target is null)
            return null;

        var onClick = EventCallback.Factory.Create(receiver, () => open(target));
        return builder =>
        {
            builder.OpenComponent<MessageContextLink>(0);
            builder.AddComponentParameter(1, nameof(Text), text);
            builder.AddComponentParameter(2, nameof(OnClick), onClick);
            builder.CloseComponent();
        };
    }

    public static RenderFragment? For(object receiver, ConversationTarget? target, string text, ConversationPanel panel) =>
        For(receiver, target, text, opened =>
        {
            panel.Show(opened);
            return Task.CompletedTask;
        });
}

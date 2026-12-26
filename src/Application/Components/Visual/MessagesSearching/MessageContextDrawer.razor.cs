using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class MessageContextDrawerComponent : ComponentBase, IAsyncDisposable
{
    [Inject]
    protected IJSInvoker JsInvoker { get; set; } = default!;

    // Set by the caller on every render.
    [Parameter, EditorRequired] public ConversationSource Source { get; set; } = default!;

    /// <summary>Null keeps the panel closed.</summary>
    [Parameter] public ConversationTarget? Target { get; set; }

    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>1-based.</summary>
    [Parameter] public int MatchNumber { get; set; }

    [Parameter] public int MatchCount { get; set; }

    [Parameter] public EventCallback OnPrevious { get; set; }

    [Parameter] public EventCallback OnNext { get; set; }

    protected const string Width = "680";

    protected bool HasNavigation => MatchCount > 0;

    protected string MatchText => $"Match {NumberFormat.Integer(MatchNumber)} of {NumberFormat.Integer(MatchCount)}";

    private ConversationTarget? _scrolledTarget;

    private DotNetObjectReference<MessageContextDrawerComponent>? _selfReference;

    // The task, not its result, so a render during the setup does not start a second listener.
    private Task<IAsyncDisposable?>? _escapeListener;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Target is null)
        {
            _scrolledTarget = null;
            await StopListeningForEscape();
            return;
        }

        _escapeListener ??= JsInvoker.ListenForEscape(_selfReference ??= DotNetObjectReference.Create(this));

        if (ReferenceEquals(_scrolledTarget, Target))
            return;

        _scrolledTarget = Target;
        await JsInvoker.ScrollIntoView(MessageContextComponent.TargetElementId, Target.Alignment);
    }

    [JSInvokable]
    public Task CloseOnEscape() => InvokeAsync(CloseIfOpen);

    protected Task CloseIfOpen() => Target is null ? Task.CompletedTask : OnClose.InvokeAsync();

    private async Task StopListeningForEscape()
    {
        if (_escapeListener is not { } listening)
            return;

        _escapeListener = null;
        if (await listening is { } listener)
            await listener.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await StopListeningForEscape();
        }
        finally
        {
            _selfReference?.Dispose();
        }
    }
}

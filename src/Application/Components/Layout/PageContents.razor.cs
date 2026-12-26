using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;

namespace MultiMessengerAnalytics.Application.Components.Layout;

/// <summary>Filled in the browser by <c>js/page-contents.js</c>, so Blazor renders only the empty <c>nav</c> and never
/// touches it again; the list of the page's tabs beside it renders on its own.</summary>
public class PageContentsComponent : ComponentBase, IAsyncDisposable
{
    [Inject]
    protected IJSInvoker JsInvoker { get; set; } = default!;

    protected ElementReference Nav { get; set; }

    private bool _isAttached;

    protected override bool ShouldRender() => false;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        _isAttached = await JsInvoker.AttachPageContents(Nav);
    }

    public async ValueTask DisposeAsync()
    {
        if (_isAttached)
            await JsInvoker.DetachPageContents(Nav);
    }
}

using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>Only what the statistics pages show: unlike the time settings beside it, a change recomputes nothing.</summary>
public class ViewModeRowComponent : ComponentBase
{
    [Parameter] public bool IsSimpleView { get; set; }

    [Parameter] public EventCallback<bool> IsSimpleViewChanged { get; set; }

    private bool? _choosing;

    protected bool ShownView => _choosing ?? IsSimpleView;

    // The browser moves its own radio pick on the click, and only a drawn change of the group moves it again: the choice
    // is drawn before it is saved, so a save that fails draws the saved view over it. A group handed nothing new keeps
    // the clicked choice, hence handled here and not passed through.
    protected async Task OnChosen(bool isSimpleView)
    {
        _choosing = isSimpleView;
        await Task.Yield();
        try
        {
            await IsSimpleViewChanged.InvokeAsync(isSimpleView);
        }
        finally
        {
            _choosing = null;
        }
    }

    protected static string SimpleText => LowerFirst(StatisticsViewScale.SimpleScale);

    protected static string FullText => LowerFirst(StatisticsViewScale.FullScale);

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];
}

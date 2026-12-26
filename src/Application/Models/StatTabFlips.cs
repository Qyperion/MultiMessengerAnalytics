namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A tab flip skips the page re-render, so a tab that must react to being left hears of it here.</summary>
public sealed class StatTabFlips
{
    public event EventHandler? Flipped;

    public void Notify() => Flipped?.Invoke(this, EventArgs.Empty);
}

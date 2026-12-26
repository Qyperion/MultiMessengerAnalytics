using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A pause the messenger asked for, which a load sits out before it tries again.</summary>
/// <param name="MessengerName">From the messenger's own demand to wait, so the sentence names the one that asked.</param>
public sealed record ProviderWait(string MessengerName, DateTimeOffset Until)
{
    /// <summary>Counted to the second, so the page shows the wait running out.</summary>
    public string Sentence(DateTimeOffset now)
    {
        var left = Until - now;
        var resuming = left > TimeSpan.Zero
            ? $"resuming in {DurationFormat.FromSeconds((long)Math.Ceiling(left.TotalSeconds))}"
            : "resuming now";
        return $"{MessengerName} asked to wait — {resuming}";
    }
}

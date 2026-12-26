using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>A workflow's Data whose load a page shows: it hears of each pause the messenger asks for, for as long as the
/// pause lasts.</summary>
public interface IShowsProviderWaits
{
    void BeginProviderWait(ProviderWait wait);

    void EndProviderWait();

    /// <summary>Cancelled once the user stops the load: what it waits for then ends at once, and it asks nothing more
    /// (<see cref="Steps.LoadStoppedException"/>).</summary>
    CancellationToken StopToken => CancellationToken.None;
}

namespace MultiMessengerAnalytics.Application.Models;

public sealed record ScoutingProgress(int Total, int CountsLoaded, int PhotosLoaded, bool IsActive, int PhotosFailed = 0)
{
    public int CountsRemaining => Math.Max(0, Total - CountsLoaded);

    // A failed photo is never retried, so it counts as resolved; otherwise one missing photo stalls the bar forever.
    public int PhotosResolved => Math.Min(Total, PhotosLoaded + PhotosFailed);
    public int PhotosRemaining => Math.Max(0, Total - PhotosResolved);

    public double CountsPercent => Total == 0 ? 100 : Math.Floor(100.0 * CountsLoaded / Total);
    public double PhotosPercent => Total == 0 ? 100 : Math.Floor(100.0 * PhotosResolved / Total);

    public bool IsComplete => CountsRemaining == 0 && PhotosRemaining == 0;
}

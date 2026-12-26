using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Services;

public interface IDataFolder
{
    string Path { get; }

    bool CanOpen { get; }

    /// <summary>The desktop app keeps its window's browser profile in the folder; a browser page keeps none there.</summary>
    bool HoldsWindowCache { get; }

    Task OpenAsync();

    /// <summary>Reads the file system, so call it off the circuit.</summary>
    DataFolderFiles MeasureFiles();
}

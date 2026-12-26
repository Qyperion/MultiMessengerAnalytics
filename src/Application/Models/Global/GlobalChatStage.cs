namespace MultiMessengerAnalytics.Application.Models.Global;

public enum GlobalChatStage
{
    Preparing,

    /// <summary>Nothing is cached: every chunk comes over the network.</summary>
    Downloading,

    LoadingCache,

    DownloadingNew,

    Summarizing,
}

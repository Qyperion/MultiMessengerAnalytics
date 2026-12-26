namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

[Flags]
public enum UserSettings : uint
{
    None = 0,

    EnableCaching = 1,
    CacheBasicUserInfo = 2,
    CacheConversationsList = 4,
    CachePhotos = 8,
    CacheMessagesCount = 16,
    CacheMessages = 32,
    CacheEverything = EnableCaching | CacheBasicUserInfo | CacheConversationsList |
                      CachePhotos | CacheMessagesCount | CacheMessages,

    // An easter egg of the loading pages: a second, larger GIF and the offer of music.
    ShowLoadingExtras = 64,

    ShowDebugTab = 128,

    // Groups only, where the provider looks up who reacted; off by default because it slows loading.
    FetchReactionIdentities = 256,

    CollapsePeriodTimeline = 512,

    ShowCommonWords = 1024,

    StayOnFinishedGlobalRun = 2048,

    // Off only hides the menu group; its pages still open by their address.
    ShowDiagnostics = 4096,

    // Hides only Home's card about the first Global run; the menu and the Global page still offer it.
    HideGlobalStartOnHome = 8192,

    // A statistics page shows one row of its main tabs; every analysis is still computed whole.
    SimpleView = 16384,

    Default = CacheEverything | ShowDiagnostics,
}

namespace MultiMessengerAnalytics.Application.Utilities;

public static class StoredKeyText
{
    /// <summary>What the encryption on the disk is good for, which depends on how the system lets the app store its
    /// keys.</summary>
    public static string Protection { get; } = OperatingSystem.IsWindows()
        ? "The keys lie in the same folder, locked to your Windows user: a copy of the folder cannot be opened by another user or on another computer."
        : "The keys lie in the same folder, so whoever has a copy of it can read the chats.";
}

using MultiMessengerAnalytics.Application.Navigation;

using System.Runtime.InteropServices;

namespace MultiMessengerAnalytics.Desktop;

/// <summary>What the app has to say while it has no window of its own. Outside Windows it goes to the terminal: a dialog
/// there needs the very libraries whose lack may be the message.</summary>
internal static class MessageBox
{
    private const uint RetryCancelButtons = 0x5;
    private const uint ErrorIcon = 0x10;
    private const uint InformationIcon = 0x40;
    private const int RetryAnswer = 4;

    public static void ShowError(string text)
    {
        if (OperatingSystem.IsWindows())
            _ = MessageBoxW(IntPtr.Zero, text, BrowserTitle.AppName, ErrorIcon);
        else
            Console.Error.WriteLine(text);
    }

    /// <returns>Whether the user chose “Retry”.</returns>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static bool AskToRetry(string text) =>
        MessageBoxW(IntPtr.Zero, text, BrowserTitle.AppName, RetryCancelButtons | InformationIcon) == RetryAnswer;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}

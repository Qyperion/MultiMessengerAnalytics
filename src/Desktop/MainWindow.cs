using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Hosting.Services;

using Photino.NET;

using Serilog;

using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;

namespace MultiMessengerAnalytics.Desktop;

/// <summary>The system's own browser control in a window: WebView2 on Windows, WKWebView on macOS, WebKitGTK on Linux.</summary>
internal sealed class MainWindow
{
    private const string IconFile = "app.ico";
    private const string BlankPage = "<!doctype html><title></title>";

    /// <summary>Of the one frame the app has, the video behind the Settings page.</summary>
    private const string FrameHost = "www.youtube.com";

    /// <summary>What <c>js/desktop-window.js</c> puts before the page's title.</summary>
    private const string TitleMessage = "title:";

    /// <summary>In pixels of a screen at 100 %: the smallest size the pages are laid out for.</summary>
    private static readonly Size LogicalSize = new(1920, 1080);

    private readonly PhotinoApplication _application = new() { Name = BrowserTitle.AppName };
    private readonly PhotinoWindow _window = new();
    private readonly Task<Uri> _address;
    private readonly BrowserAdmission _admission;

    /// <param name="address">Known only once the server has started: the port may be Kestrel's choice.</param>
    /// <param name="profileFolder">Read on Windows alone: WebKit keeps its files where the system tells it to.</param>
    /// <param name="debuggingPort">Read on Windows alone: WebKit does not speak the DevTools protocol.</param>
    public MainWindow(Task<Uri> address, BrowserAdmission admission, string profileFolder, int? debuggingPort, bool allowsDevTools)
    {
        _address = address;
        _admission = admission;

        _window.LogVerbosity = 0;
        _window
            .SetTitle(BrowserTitle.AppName)
            .SetIconFile(Path.Combine(AppContext.BaseDirectory, IconFile))
            .SetUseOsDefaultSize(false)
            .SetSize(LogicalSize)
            .Center()
            .LoadString(BlankPage);

        // PhotinoX opens all of these unless told not to.
        _window
            .SetGrantBrowserPermissions(false)
            .SetMediaAutoplayEnabled(false)
            .SetMediaStreamEnabled(false)
            .SetFileSystemAccessEnabled(false)
            .SetJavascriptClipboardAccessEnabled(false)
            .SetGeneralAutofillEnabled(false)
            .SetPasswordAutosaveEnabled(false)
            .SetStatusBarEnabled(false)
            .SetDevToolsEnabled(allowsDevTools);

        // SmartScreen would send the addresses the window opens to Microsoft, and the window opens only the app.
        _window.SetReputationCheckingRequired(false);

        // The control's own user agent, not PhotinoX's: the libraries of the page tell the browser by it.
        _window.UserAgent = null;

        if (OperatingSystem.IsWindows())
        {
            _window.SetUserDataFolder(profileFolder);
            if (debuggingPort is { } port)
                _window.SetBrowserControlInitParameters(string.Create(CultureInfo.InvariantCulture, $"--remote-debugging-port={port}"));
        }

        _window.WebMessageReceived += (_, message) => ShowTitle(message.Message);
        _window.NewWindowRequested += (_, request) => OpenOutside(request.Uri);
        _window.NavigationStarting += KeepInside;

        // An address asked for before the control has shown its first page is dropped without a word.
        _window.InitialContentLoaded += (_, _) => ShowAppOnceStarted();
    }

    /// <summary>Whether the system has the browser control: Windows 10 may lack the WebView2 Runtime, and many a Linux
    /// lacks WebKitGTK, without which PhotinoX's library does not load.</summary>
    public static bool HasBrowserControl => OperatingSystem.IsWindows()
        ? PhotinoApplication.IsWebView2RuntimeAvailable()
        : NativeLibrary.TryLoad("PhotinoX.Native", typeof(PhotinoWindow).Assembly, searchPath: null, out _);

    /// <summary>Shows the window and returns once it is closed. Call on the process's main thread.</summary>
    public void Run()
    {
        _window.Initialize();
        FitToScreen();
        _application.Run(_window);
    }

    public void ComeForward() => _application.Dispatcher.BeginInvoke(() => _window.BringToFront());

    /// <summary>For a page that is gone: its process has died, or a file has taken its place, which is what WebKit on macOS
    /// does with one the page wants saved.</summary>
    public void ReloadPage() => _application.Dispatcher.BeginInvoke(() =>
    {
        // WebKit forgets the address of a page whose process has died.
        var page = Uri.TryCreate(_window.CurrentUrl, UriKind.Absolute, out var current) && IsOfTheApp(current) ? current : _address.Result;
        Log.Warning("The window has lost its page and opens {Page}", page);
        _window.Load(page);
    });

    public void Close() => _application.Dispatcher.BeginInvoke(_window.Close);

    private void FitToScreen()
    {
        // Windows gives the screen in its own pixels, the others in the window's.
        var screen = _window.MainMonitor;
        var scale = OperatingSystem.IsWindows() ? screen.Scale : 1;
        var area = new Size((int)(screen.WorkArea.Width / scale), (int)(screen.WorkArea.Height / scale));
        if (LogicalSize.Width <= area.Width && LogicalSize.Height <= area.Height)
            return;

        // A screen of exactly 1920 x 1080 loses the taskbar's height, so there the window takes all that is left. It is
        // shown first: on Linux and macOS a hidden window ignores the order.
        _window.SetSize(area.Width * 3 / 4, area.Height * 3 / 4).Center().Show();
        _window.SetMaximized(true);
    }

    // Not by await in the window's code: its continuation is posted to the window's loop, and the post throws once a
    // window closed before the server started has ended the loop. The dispatcher drops the call instead.
    private void ShowAppOnceStarted() =>
        _ = _address.ContinueWith(server => _application.Dispatcher.BeginInvoke(() => ShowApp(server)), TaskScheduler.Default);

    private void ShowApp(Task<Uri> server)
    {
        if (server.IsCompletedSuccessfully)
        {
            _window.Load(_admission.NewEntryLink(server.Result));
            Log.Information("The window shows {Address}", server.Result);
            return;
        }

        var failure = server.Exception?.GetBaseException();
        Log.Fatal(failure, "The window could not show the app");
        _window.ShowMessage(BrowserTitle.AppName, failure?.Message ?? "The app did not start.", icon: PhotinoDialogIcon.Error);
        _window.Close();
    }

    private void ShowTitle(string message)
    {
        if (message.StartsWith(TitleMessage, StringComparison.Ordinal))
            _window.Title = message[TitleMessage.Length..] is { Length: > 0 } title ? title : BrowserTitle.AppName;
    }

    // A link meant for a new tab would otherwise go nowhere.
    private static void OpenOutside(Uri address)
    {
        if (SystemBrowser.IsWebAddress(address.ToString()))
            SystemBrowser.TryOpen(address.ToString());
    }

    private void KeepInside(object? sender, NavigationStartingEventArgs navigation)
    {
        if (navigation.Uri.Scheme is "about" or "data" or "blob" || !_address.IsCompletedSuccessfully)
            return;

        if (IsOfTheApp(navigation.Uri))
            return;

        // WebKitGTK asks about a page's frames too, and does not tell them from the page.
        if (OperatingSystem.IsLinux() && navigation.Uri.Host == FrameHost)
            return;

        navigation.Cancel = true;
        OpenOutside(navigation.Uri);
    }

    private bool IsOfTheApp(Uri address) => address.Scheme == _address.Result.Scheme && address.Authority == _address.Result.Authority;
}

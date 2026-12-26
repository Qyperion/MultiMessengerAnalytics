using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.HostFiltering;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Desktop.Services;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using Serilog;

namespace MultiMessengerAnalytics.Desktop;

internal static class Program
{
    /// <summary>Chromium's own switch, given to the app: <c>--remote-debugging-port=9222</c> opens the window to a UI
    /// check that drives it over the DevTools protocol.</summary>
    private const string DebuggingPortSwitch = "remote-debugging-port";

    private const string Address = "http://127.0.0.1:47860";
    private static readonly string[] LoopbackHosts = ["127.0.0.1", "localhost", "[::1]"];

    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(2);

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception exception)
        {
            // A windowed app has no console: without this a start that fails shows the user nothing at all.
            Log.Fatal(exception, "The desktop host stopped on an error");
            MessageBox.ShowError(exception.Message);
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static int Run(string[] args)
    {
        // The exe may be started from any folder: its settings and wwwroot lie beside it.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });

        var storage = new StorageSettings();
        builder.Configuration.GetSection(SettingsSections.StorageOptionsSection).Bind(storage);

        // Before anything opens a file of the data folder: a second start only brings the running app forward.
        using var instance = SingleInstance.Acquire(storage.RootDirectory, nameof(Desktop));
        if (instance is null)
            return 0;

        var bootstrapLogging = new LoggerOptions();
        builder.Configuration.GetSection(SettingsSections.LoggerOptionsSection).Bind(bootstrapLogging);
        Log.Logger = LogProvider.BootstrapFileLogger(storage.Resolve(bootstrapLogging.LogFilePath)).CreateBootstrapLogger();

        if (string.IsNullOrEmpty(builder.Configuration[WebHostDefaults.ServerUrlsKey]))
            builder.UseLoopbackAddress(Address);

        AddDesktopServices(builder.Services);
        builder.ConfigureSharedWebHost();
        builder.Services.ConfigureStoredTokenAuth();

        // A packaged app has no console to read, so its log goes to the file whatever the shared settings say.
        builder.Services.PostConfigure<LoggerOptions>(options => options.IsEnabledFileLog = true);

        var app = builder.Build();
        Log.Information("Starting desktop host");

        app.UseBrowserAdmission();
        app.UseSharedErrorHandler();
        app.ConfigureSharedPipeline();
        if (OperatingSystem.IsMacOS())
            app.MapFileSaving(DownloadsFolder.OfUser);

        // The window is drawn while the server starts: the two take about as long, so neither waits for the other.
        var address = Task.Run(async () =>
        {
            await app.StartAsync().ConfigureAwait(false);
            return new Uri(app.Urls.First());
        });

        if (MainWindow.HasBrowserControl)
            ShowInWindow(app, storage, instance, address);
        else
            ShowInSystemBrowser(app, instance, address.GetAwaiter().GetResult());

        instance.StopListening();
        return Stop(app, address);
    }

    // Before the shared services, which add their own only when the host has none.
    private static void AddDesktopServices(IServiceCollection services)
    {
        // A site whose name was made to lead to this machine is refused by that name.
        services.Configure<HostFilteringOptions>(options => options.AllowedHosts = LoopbackHosts);

        // The window alone uses the server, and the server stops once it is closed. A connection its browser control still holds
        // would keep the app alive unseen for the 30 s of the default, and a start meanwhile would wait for its end.
        services.Configure<HostOptions>(options => options.ShutdownTimeout = ShutdownTimeout);

        services.AddSingleton<IDataFolder, DesktopDataFolder>();
        services.AddSingleton<IExternalLinkOpener, SystemBrowserLinkOpener>();

        services.AddSingleton<PageWatch>();
        services.AddSingleton<CircuitHandler>(provider => provider.GetRequiredService<PageWatch>());
    }

    private static void ShowInWindow(WebApplication app, StorageSettings storage, SingleInstance instance, Task<Uri> address)
    {
        var window = new MainWindow(
            address,
            app.Services.GetRequiredService<BrowserAdmission>(),
            storage.Resolve(DesktopDataFolder.WindowProfileFolder),
            app.Configuration.GetValue<int?>(DebuggingPortSwitch),
            app.Environment.IsDevelopment());
        instance.OnShowRequested(window.ComeForward);
        app.Services.GetRequiredService<PageWatch>().OnPageLost(window.ReloadPage);

        // Ctrl+C in a terminal stops the server, and a window without one shows nothing.
        using var stopping = app.Lifetime.ApplicationStopping.Register(window.Close);
        window.Run();
    }

    // The same server answers any browser the app has let in, so a machine without the browser control still gets the
    // app. The browser forgets its admission when it closes, and only this process can let it in again.
    private static void ShowInSystemBrowser(WebApplication app, SingleInstance instance, Uri address)
    {
        var admission = app.Services.GetRequiredService<BrowserAdmission>();
        Log.Warning("The system has no browser control: {Address} opens in the system browser", address);
        instance.OnShowRequested(() => SystemBrowser.TryOpen(admission.NewEntryLink(address).ToString()));
        if (!OperatingSystem.IsWindows())
        {
            var link = admission.NewEntryLink(address).ToString();
            Console.WriteLine($"{BrowserTitle.AppName} opens in your browser, as this system has no WebKitGTK 4.1 for a window of its own.");
            Console.WriteLine($"The link works once: {link}");
            Console.WriteLine("Ctrl+C stops the app.");
            SystemBrowser.TryOpen(link);
            app.Lifetime.ApplicationStopping.Register(instance.StopListening);
            app.WaitForShutdown();
            return;
        }

        do
            SystemBrowser.Open(admission.NewEntryLink(address).ToString());
        while (MessageBox.AskToRetry($"{BrowserTitle.AppName} is open in your browser.\n\n“Retry” opens it again, “Cancel” quits."));
    }

    // Off the window's thread: its loop has ended, so nothing would run a continuation posted to it.
    private static int Stop(WebApplication app, Task<Uri> address) =>
        Task.Run(async () =>
        {
            try
            {
                await address.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The window has already told the user why the server did not start.
                return 1;
            }

            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
            return 0;
        }).GetAwaiter().GetResult();
}

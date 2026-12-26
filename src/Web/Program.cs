using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using Serilog;

namespace MultiMessengerAnalytics.Web;

public static class Program
{
    /// <summary>A port easy to remember, registered to no service and taken by no program people are known to run.</summary>
    private const string Address = "http://localhost:7733";

    public static int Main(string[] args)
    {
        Log.Logger = LogProvider.CreateStandardLogger();

        // The app may be started from any folder: its settings and wwwroot lie beside it.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });

        if (builder.Configuration.IsDemo || builder.Configuration.NamesAddress)
        {
            var app = Build(builder);
            if (!app.Environment.IsDevelopment())
            {
                app.UseHsts();
                app.UseHttpsRedirection();
            }

            app.ConfigureSharedPipeline();
            app.Run();
            return 0;
        }

        try
        {
            RunForItsUser(builder);
            return 0;
        }
        catch (Exception exception)
        {
            Log.Fatal(exception, "The app stopped on an error");
            Console.Error.WriteLine($"{BrowserTitle.AppName} did not start: {exception.Message}");

            // A console opened by a click closes with the program, and the reason with it.
            if (OperatingSystem.IsWindows())
            {
                Console.Error.WriteLine("Press Enter to close this window.");
                Console.ReadLine();
            }

            return 1;
        }
    }

    /// <summary>Someone has just started the program, by a click perhaps, and said nothing of where to listen: the app opens
    /// in the browser, and the console says what a person needs and not what a server logs.</summary>
    private static void RunForItsUser(WebApplicationBuilder builder)
    {
        var storage = new StorageSettings();
        builder.Configuration.GetSection(SettingsSections.StorageOptionsSection).Bind(storage);
        using var instance = SingleInstance.Acquire(storage.RootDirectory, nameof(Web));
        if (instance is null)
        {
            Console.WriteLine($"{BrowserTitle.AppName} runs already: its page opens in your browser.");
            return;
        }

        builder.UseLoopbackAddress(Address);
        builder.Services.PostConfigure<LoggerOptions>(options =>
        {
            options.IsEnabledFileLog = true;
            options.ConsoleLogMinimumLevel = nameof(LogLevel.Error);
        });

        var app = Build(builder);
        app.ConfigureSharedPipeline();
        app.Start();
        var address = app.Urls.First();
        Console.WriteLine($"""

            {BrowserTitle.AppName} is open in your browser: {address}
            {(OperatingSystem.IsWindows() ? "Close this window" : "Press Ctrl+C")} to stop it.

            """);
        SystemBrowser.TryOpen(address);
        instance.OnShowRequested(() => SystemBrowser.TryOpen(address));
        app.Lifetime.ApplicationStopping.Register(instance.StopListening);
        app.WaitForShutdown();
        app.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private static WebApplication Build(WebApplicationBuilder builder)
    {
        builder.ConfigureSharedWebHost();
        if (builder.Configuration.IsDemo)
            builder.Services.ConfigureDemo();
        else
            builder.Services.ConfigureCookieAuth();

        var app = builder.Build();
        Log.Information("Starting web host");

        app.UseSharedErrorHandler();
        return app;
    }
}

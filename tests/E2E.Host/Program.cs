using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using Serilog;

namespace MultiMessengerAnalytics.E2E.Host;

/// <summary>The Web host with the made-up messenger of <c>ConversationProvider.Synthetic</c> beside the providers it ships,
/// for the browser tests of what only a live messenger does.</summary>
public static class Program
{
    private const string ProviderSettings = "syntheticSettings.json";

    public static void Main(string[] args)
    {
        Log.Logger = LogProvider.CreateStandardLogger();

        var builder = WebApplication.CreateBuilder(args);
        AddSettings(builder, args);

        builder.ConfigureSharedWebHost();
        builder.Services.ConfigureCookieAuth();

        var app = builder.Build();
        Log.Information("Starting the test host");

        app.UseSharedErrorHandler();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.ConfigureSharedPipeline();

        app.Run();
    }

    // The content root holds only links to the Web host's settings, so they are read from the output folder, and the
    // environment and the command line are added again to keep their place above the files.
    private static void AddSettings(WebApplicationBuilder builder, string[] args) =>
        builder.Configuration
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false, reloadOnChange: false)
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, $"appsettings.{builder.Environment.EnvironmentName}.json"), optional: true, reloadOnChange: false)
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, ProviderSettings), optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddCommandLine(args);
}

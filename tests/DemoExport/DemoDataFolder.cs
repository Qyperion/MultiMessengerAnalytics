using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.TestData.Scenario;

using WorkflowCore.Interface;

namespace MultiMessengerAnalytics.DemoExport;

/// <summary>Makes a data folder in which the made-up account is signed in, its first setup is done and Global statistics
/// is counted, so a host over it opens on finished pages: the desktop one at once, the Web one by “Continue as”. The app's
/// own services do it, with no web server and no page.</summary>
public static class DemoDataFolder
{
    /// <summary>Only such a folder is written to: the app's own one holds a person's chats.</summary>
    public static bool IsFree(string path) =>
        !File.Exists(path) && (!Directory.Exists(path) || !Directory.EnumerateFileSystemEntries(path).Any());

    /// <summary>A preparation that fails leaves the folder as it was: empty or absent.</summary>
    public static async Task<PreparedDemo> PrepareAsync(string path, World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!IsFree(path))
            throw new ArgumentException($"The folder {path} is not empty.", nameof(path));

        var isNew = !Directory.Exists(path);
        try
        {
            return await RunAsync(path, world).ConfigureAwait(false);
        }
        catch
        {
            Clear(path, isNew);
            throw;
        }
    }

    private static async Task<PreparedDemo> RunAsync(string path, World world)
    {
        using var host = BuildHost(path);
        await host.StartAsync().ConfigureAwait(false);
        host.Services.StartSharedWorkflowHost();
        try
        {
            var scope = host.Services.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
                return await new DemoSession(scope.ServiceProvider, stopping).PrepareAsync(world).ConfigureAwait(false);
            }
        }
        finally
        {
            host.Services.GetRequiredService<IWorkflowHost>().Stop();
            await host.StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static IHost BuildHost(string path)
    {
        // Empty: no settings file or variable of the machine may point it at the app's own data folder.
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        var settings = AppSettings();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{SettingsSections.StorageOptionsSection}:{nameof(StorageSettings.RootDirectory)}"] = path,
            // The cache rows carry the version too, and the app reads only what bears its own of either.
            [JwtVersionKey] = settings[JwtVersionKey],
            [JwtIssuerKey] = settings[JwtIssuerKey],
            [$"{SettingsSections.ConversationProvidersOptionsSection}:{nameof(ConversationProvidersSettings.EnabledConversationProviders)}:0"] =
                typeof(TelegramExportConversationProviderInfo).Assembly.GetName().Name,
        });
        builder.Services
            .ConfigureSharedDependencies(builder.Configuration)
            .ConfigureSharedConversationProviders(builder.Configuration)
            .ConfigureStoredTokenAuth();
        return builder.Build();
    }

    private const string JwtVersionKey = $"{SettingsSections.JwtOptionsSection}:{nameof(JwtSettings.Version)}";
    private const string JwtIssuerKey = $"{SettingsSections.JwtOptionsSection}:{nameof(JwtSettings.Issuer)}";

    private static IConfigurationRoot AppSettings() =>
        new ConfigurationBuilder().AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false).Build();

    private static void Clear(string path, bool withTheFolder)
    {
        var folder = new DirectoryInfo(path);
        if (!folder.Exists)
            return;

        foreach (var file in folder.EnumerateFiles())
            file.Delete();
        foreach (var subfolder in folder.EnumerateDirectories())
            subfolder.Delete(recursive: true);
        if (withTheFolder)
            folder.Delete();
    }
}

/// <param name="Summary">What the import took.</param>
/// <param name="GlobalPrivateChats">How many private chats Global statistics counts.</param>
/// <param name="GlobalGroups">How many groups it counts.</param>
public sealed record PreparedDemo(FileImportSummary Summary, int GlobalPrivateChats, int GlobalGroups);

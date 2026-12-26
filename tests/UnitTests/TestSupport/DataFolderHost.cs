using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>The services of a host over a data folder, without its web server.</summary>
internal static class DataFolderHost
{
    public static ServiceProvider Over(string folder, bool isDemo = false, bool isDesktop = false)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:RootDirectory"] = folder,
                ["JwtConfiguration:Version"] = "1",
                ["JwtConfiguration:Issuer"] = "MultiMessengerAnalytics",
                ["ConversationProvidersConfiguration:EnabledConversationProviders:0"] =
                    typeof(TelegramExportConversationProviderInfo).Assembly.GetName().Name,
            })
            .Build();
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IHostApplicationLifetime>(new StoppableHostLifetime())
            .ConfigureSharedDependencies(configuration)
            .ConfigureSharedConversationProviders(configuration);
        services = (isDemo, isDesktop) switch
        {
            (true, _) => services.ConfigureDemo(),
            (_, true) => services.ConfigureStoredTokenAuth(),
            _ => services.ConfigureCookieAuth(),
        };
        return services.BuildServiceProvider();
    }

    /// <summary>With everything the Web host draws its pages by, under the settings it ships.</summary>
    /// <param name="configure">Stands in for what only a web server and a browser give.</param>
    public static ServiceProvider WebOver(string folder, bool isDemo, Action<IServiceCollection> configure)
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:RootDirectory"] = folder })
            .Build();
        var environment = new TestWebHostEnvironment();
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<IHostApplicationLifetime>(new StoppableHostLifetime())
            .AddSingleton<IWebHostEnvironment>(environment)
            .ConfigureSharedWebServices(configuration, environment);
        services = isDemo ? services.ConfigureDemo() : services.ConfigureCookieAuth();
        configure(services);
        return services.BuildServiceProvider();
    }
}

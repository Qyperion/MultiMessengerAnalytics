using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Auth;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static partial class SharedServiceExtensions
{
    // No visitor uploads a file; the largest message the pages were seen to send is about 10 KB.
    private const long DemoMaxSignalRMessageSize = 1024 * 1024;

    // Each circuit a visitor left holds the chats they opened, on a server of a small memory.
    private const int DemoMaxDisconnectedCircuits = 5;
    private static readonly TimeSpan DemoDisconnectedCircuitRetention = TimeSpan.FromMinutes(1);

    extension(IConfiguration configuration)
    {
        public bool IsDemo => configuration.GetValue<bool>($"{SettingsSections.DemoOptionsSection}:Enabled");
    }

    extension(IServiceCollection services)
    {
        /// <summary>Call after the shared services, in place of an auth: every visitor is signed in as the data folder's
        /// one account, and nothing they do is stored.</summary>
        public IServiceCollection ConfigureDemo()
        {
            services.Replace(ServiceDescriptor.Singleton(new DemoMode(IsOn: true)));

            // The registrations themselves, so every reader of a store gets the wrapper, whatever way it takes to it.
            services.Wrap<ICacheService>(cache => new ReadOnlyCacheService(cache));
            services.Wrap<ISessionStore>(sessions => new ReadOnlySessionStore(sessions));

            services.AddSingleton<DemoAccount>();
            services.AddSingleton<IAuthTokenStore>(serviceProvider => serviceProvider.GetRequiredService<DemoAccount>());
            services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<DemoAccount>());
            services.AddJwtAuthentication<JwtStoreAuthenticationHandler>();

            // Every visitor sees the same chats under the same settings, so each is counted once.
            services.AddSingleton<SharedAnalyses>();
            services.AddHostedService<DemoWarmUp>();

            services.Configure<HubOptions>(options => options.MaximumReceiveMessageSize = DemoMaxSignalRMessageSize);
            services.Configure<CircuitOptions>(options =>
            {
                options.DisconnectedCircuitMaxRetained = DemoMaxDisconnectedCircuits;
                options.DisconnectedCircuitRetentionPeriod = DemoDisconnectedCircuitRetention;
            });

            return services;
        }

        private void Wrap<TService>(Func<TService, TService> wrap) where TService : class
        {
            var registered = services.Last(service => service.ServiceType == typeof(TService));
            var create = registered.ImplementationFactory
                ?? throw new InvalidOperationException($"{typeof(TService).Name} is not registered by a factory.");
            services.Replace(ServiceDescriptor.Describe(
                typeof(TService), serviceProvider => wrap((TService)create(serviceProvider)), registered.Lifetime));
        }
    }
}

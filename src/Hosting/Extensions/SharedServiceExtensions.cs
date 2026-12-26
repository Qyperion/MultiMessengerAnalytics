using LiteDB;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Services.Export;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Auth;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static partial class SharedServiceExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection ConfigureSharedDependencies(IConfiguration configuration)
        {
            return services
                .AddStorage(configuration)
                .AddJwt(configuration)
                .AddCircuitState()
                .AddEncryptedCache()
                .AddGlobalStores()
                .AddDiagnostics(configuration)
                .AddWorkflows();
        }

        public IServiceCollection ConfigureSharedConversationProviders(IConfiguration configuration)
        {
            var conversationProviderSettings = new ConversationProvidersSettings();
            configuration.GetSection(SettingsSections.ConversationProvidersOptionsSection).Bind(conversationProviderSettings);
            if (!SharedSettingsValidator.IsValidConversationProvidersSettings(conversationProviderSettings))
            {
                throw new OptionsValidationException(
                    nameof(ConversationProvidersSettings),
                    typeof(ConversationProvidersSettings),
                    ["ConversationProvidersConfiguration must include at least one provider name"]);
            }

            var conversationProviders = ConversationProviderLoader.LoadConversationProviders(conversationProviderSettings);
            foreach (var conversationProvider in conversationProviders)
                conversationProvider.ConfigureServices(services);

            services.AddSingleton<IReadOnlyCollection<IConversationProviderInfo>>(conversationProviders.Select(x => x.GetConversationProviderInfo()).ToArray());

            return services;
        }

        private IServiceCollection AddStorage(IConfiguration configuration)
        {
            services.AddOptions<StorageSettings>()
                .Bind(configuration.GetSection(SettingsSections.StorageOptionsSection));
            services.AddSingleton<IStorageSettings>(p =>
            {
                // Whoever writes into the folder asks for its path here first.
                var storage = p.GetRequiredService<IOptions<StorageSettings>>().Value;
                storage.CreateRootDirectory();
                return storage;
            });
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton<IDataFolder, DataFolder>();
            services.TryAddSingleton<IExternalLinkOpener, ExternalLinkOpener>();

            return services
                .AddSingleton<LiteDatabaseProvider>()
                .AddSingleton<ISessionStore>(p => new LiteDbSessionStore(p.SharedDatabase(storage => storage.AuthDbPath)))
                .AddSingleton<DeletedSessionRowsSweeper>();
        }

        private IServiceCollection AddCircuitState()
        {
            services.TryAddSingleton(new DemoMode(IsOn: false));

            return services
                .AddScoped<IUserWrapper, UserWrapper>()
                .AddScoped<ScopedAppState>()
                // Forward to ScopedAppState's instances: a plain AddScoped<CircuitNotifier>() would create a second hub
                // whose subscribers never hear the workflows publish.
                .AddScoped(p => p.GetRequiredService<ScopedAppState>().Notifier)
                .AddScoped(p => p.GetRequiredService<ScopedAppState>().Residency)
                .AddScoped(p => p.GetRequiredService<ScopedAppState>().Services)
                .AddSingleton<IReadOnlyCollection<IDataProviderFactory>>(p => p.GetServices<IDataProviderFactory>().ToList())
                .AddScoped<IDataProviderLocator, DataProviderLocator>()
                .AddScoped<IJSInvoker, JSInvoker>()
                .AddSingleton<IExportService, ExportService>()
                .AddScoped<SignInToken>()
                .AddScoped<UserClaimsWriter>()
                .AddScoped<StatisticsSettingsSaver>()
                .AddScoped<SessionZoneChange>()
                .AddScoped<StorageUsageReader>()
                .AddScoped<AccountSession>()
                .AddScoped<SignInProgress>()
                .AddSingleton<FileUploadBroker>()
                .AddScoped<StickerArt>()
                .AddScoped<MediaPreviews>()
                .AddScoped<PairSliceService>()
                .AddScoped<PeriodSliceService>()
                .AddScoped<IWorkflowOrchestrator, WorkflowOrchestrator>()
                .AddScoped<IWrappedBuilder, WrappedBuilder>()
                .AddScoped<WrappedDeckFile>()
                .AddScoped<ISessionManager, SessionManager>();
        }

        private IServiceCollection AddEncryptedCache()
        {
            return services
                .AddScoped<ICacheService>(serviceProvider => new LiteDbCacheService(
                    serviceProvider.GetRequiredService<IDataTransformationManager>(),
                    serviceProvider.SharedDatabase(storage => storage.CacheDbPath)))
                .AddSingleton<ICompressionService, DeflateCompressionService>()
                .AddSingleton<AesKeyCache>()
                .AddScoped<IEncryptionService, AesEncryptionService>()
                .AddSingleton<ISerializationService, ProtoBufSerializationService>()
                .AddSingleton<IMetadataService, MetadataService>()
                .AddScoped<IDataTransformationManager, DataTransformationManager>()
                .AddSingleton<IDataProviderCacheService, DataProviderCacheService>();
        }

        private IServiceCollection AddGlobalStores()
        {
            return services
                // Lazy: the circuit's cache service is assigned only after login.
                .AddScoped<IGlobalSummaryStore>(serviceProvider =>
                {
                    var circuitServices = serviceProvider.GetRequiredService<CircuitServices>();
                    return new GlobalSummaryStore(() => circuitServices.CacheService);
                })
                .AddScoped<IGlobalChatSelectionStore>(serviceProvider =>
                {
                    var circuitServices = serviceProvider.GetRequiredService<CircuitServices>();
                    return new GlobalChatSelectionStore(() => circuitServices.CacheService);
                });
        }

        private IServiceCollection AddDiagnostics(IConfiguration configuration)
        {
            return services
                .AddSingleton<DiagnosticsDbStore>(serviceProvider =>
                {
                    var storage = serviceProvider.GetRequiredService<IStorageSettings>();
                    return new DiagnosticsDbStore(DiagnosticsOptionsOf(configuration, storage.DiagnosticsDbPath));
                })
                .AddSingleton<ISessionDiagnostics>(serviceProvider => serviceProvider.GetRequiredService<DiagnosticsDbStore>())
                .AddSingleton<LiteDbApiCallLog>()
                .AddSingleton<IApiCallRecorder>(serviceProvider => serviceProvider.GetRequiredService<LiteDbApiCallLog>())
                .AddSingleton<IApiCallLog>(serviceProvider => serviceProvider.GetRequiredService<LiteDbApiCallLog>())
                .AddSingleton<IWorkflowExecutionLog, LiteDbWorkflowExecutionLog>();
        }
    }

    extension(IServiceProvider serviceProvider)
    {
        /// <summary>One LiteDatabase per file for the whole process; every store borrows it instead of opening its own.</summary>
        private LiteDatabase SharedDatabase(Func<IStorageSettings, string> pathOf) =>
            serviceProvider.GetRequiredService<LiteDatabaseProvider>().Get(pathOf(serviceProvider.GetRequiredService<IStorageSettings>()));
    }

    /// <summary>A cap the configuration leaves out keeps the store's own default.</summary>
    internal static DiagnosticsOptions DiagnosticsOptionsOf(IConfiguration configuration, string databasePath)
    {
        var options = new DiagnosticsOptions { DatabasePath = databasePath };
        configuration.GetSection(SettingsSections.DiagnosticsOptionsSection).Bind(options);
        return options;
    }
}

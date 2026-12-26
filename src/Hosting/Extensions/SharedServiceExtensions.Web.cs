using AntDesign.ProLayout;

using ApexCharts;

using BlazorECharts.Runtime;
using BlazorECharts.WordCloud;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Hosting.Localization;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;
using MultiMessengerAnalytics.Infrastructure.Logging.Middleware;

using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static partial class SharedServiceExtensions
{
    // Far above any current need (photos are cached server-side, exports stream); lowering it toward the 32 KB default
    // is safe only after exercising large JS interop and renders.
    private const long MaxSignalRMessageSize = 102_400_000;

    extension(IServiceCollection services)
    {
        internal IServiceCollection ConfigureSharedWebServices(IConfiguration configuration, IWebHostEnvironment env)
        {
            services.AddOptions<LoggerOptions>()
                .Bind(configuration.GetSection(SettingsSections.LoggerOptionsSection))
                .Validate(SharedSettingsValidator.IsValidLoggerOptions, "LogConfiguration contains invalid log levels or file logging path")
                .ValidateOnStart();

            services.AddSignalR(options => options.MaximumReceiveMessageSize = MaxSignalRMessageSize);
            services.AddRegionalFormatLocalization();
            services.AddRazorComponents()
                .AddInteractiveServerComponents(options =>
                {
                    // Only switched on: outside Development the host's DetailedErrors setting still decides.
                    if (env.IsDevelopment())
                        options.DetailedErrors = true;
                });
            services.AddUiLibraries(configuration);

            services.ConfigureSharedDependencies(configuration);
            services.AddAuthorization();
            services.ConfigureSharedConversationProviders(configuration);

            return services;
        }

        private IServiceCollection AddRegionalFormatLocalization()
        {
            return services.Configure<RequestLocalizationOptions>(options =>
            {
                var supportedCultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures);
                options.DefaultRequestCulture = new RequestCulture(CultureInfo.CurrentCulture, CultureInfo.GetCultureInfo(InterfaceCulture.Name));
                options.SupportedCultures = supportedCultures;
                options.SupportedUICultures = supportedCultures;

                // The regional format comes only from the JWT claim; the system region is the sole fallback.
                options.RequestCultureProviders.Clear();
                options.RequestCultureProviders.Add(new JwtClaimRequestCultureProvider());
            });
        }

        private IServiceCollection AddUiLibraries(IConfiguration configuration)
        {
            services.AddAntDesign();
            // AddAntDesign makes the OS UI language every thread's default, and AntDesign's Table re-renders on a
            // thread-pool thread outside the request's culture; pin the default back to the interface culture.
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(InterfaceCulture.Name);
            TableSortTexts.Use();
            services.AddApexCharts();
            services.Configure<ProSettings>(configuration.GetSection(SettingsSections.AntDesignProSettingsSection));

            services.AddECharts().AddWordCloud();

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>Hosts add error handling and their pre-routing middleware before calling this.</summary>
        public void ConfigureSharedPipeline()
        {
            app.LogSinkLevels();

            app.UseContentSecurityPolicy();

            // Ahead of routing, so the re-executed request is routed again — to the app's own 404 page.
            app.UseStatusCodePagesWithReExecute(AppRoutes.NotFound, createScopeForStatusCodePages: true);

            app.UseRouting();

            app.UseAuthentication();

            // Reads the regional-format claim off the authenticated principal, so it must follow UseAuthentication.
            app.UseRequestLocalization();

            app.UseAuthorization();

            app.UseAntiforgery();

            app.UseStaticFiles();

            // After request localization: its line renders numbers invariantly whatever the user's format.
            app.UseMiddleware<LoggingMiddleware>();

            app.MapStaticAssets();

            app.MapFileUpload();

            app.MapRazorComponents<Application.App>()
                .AddInteractiveServerRenderMode()
                .AllowAnonymous();

            app.Services.SweepRowsOfDeletedSessions();
            app.Services.StartSharedWorkflowHost();
        }

        private void LogSinkLevels()
        {
            var settings = app.Services.GetRequiredService<IOptions<LoggerOptions>>().Value;
            if (settings.IsEnabledConsoleLog)
                Log.Information("Console log level: {Level}", LoggerConfigurationBuilder.SinkLevel(settings, settings.ConsoleLogMinimumLevel));

            if (settings.IsEnabledFileLog)
            {
                Log.Information(
                    "File log level: {Level}, file {LogFilePath}",
                    LoggerConfigurationBuilder.SinkLevel(settings, settings.FileLogMinimumLevel),
                    app.Services.GetRequiredService<IStorageSettings>().Resolve(settings.LogFilePath));
            }
        }
    }

    extension(IServiceProvider serviceProvider)
    {
        /// <summary>Runs before the first page, so no session of this host is created mid-sweep. A failure only leaves
        /// the rows for the next start.</summary>
        public void SweepRowsOfDeletedSessions()
        {
            try
            {
                serviceProvider.GetRequiredService<DeletedSessionRowsSweeper>().SweepAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not sweep the cache rows of deleted sessions");
            }
        }
    }
}

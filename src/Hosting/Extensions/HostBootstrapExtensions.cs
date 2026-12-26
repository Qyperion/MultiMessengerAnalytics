using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using Serilog;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class HostBootstrapExtensions
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Call after the host's own registrations: shared services register only what is missing.</summary>
        public WebApplicationBuilder ConfigureSharedWebHost()
        {
            // A build output has no wwwroot, only a list of where its files lie in the source and the packages. ASP.NET reads
            // it in Development alone, so a program started from bin by a click would show pages without styles and scripts.
            if (!builder.Environment.IsDevelopment())
                builder.WebHost.UseStaticWebAssets();

            builder.Host.UseSerilog((_, services, loggerConfiguration) =>
            {
                var loggerSettings = services.GetRequiredService<IOptions<LoggerOptions>>().Value;
                var storage = services.GetRequiredService<IStorageSettings>();
                LoggerConfigurationBuilder.Configure(
                    loggerConfiguration,
                    loggerSettings with { LogFilePath = storage.Resolve(loggerSettings.LogFilePath) });
            });

            builder.Host.UseDefaultServiceProvider((context, options) =>
            {
                options.ValidateScopes = context.HostingEnvironment.IsDevelopment();
                options.ValidateOnBuild = true;
            });

            builder.Services.ConfigureSharedWebServices(builder.Configuration, builder.Environment);

            return builder;
        }
    }
}

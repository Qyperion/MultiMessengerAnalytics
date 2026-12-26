using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.Auth;

using System.Text;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static partial class SharedServiceExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection ConfigureCookieAuth()
        {
            return services
                .AddSingleton<IAuthTokenStore, NullAuthTokenStore>()
                .AddJwtAuthentication<JwtCookieAuthenticationHandler>();
        }

        /// <summary>The token is the host's own, so every client is signed in with it: such a host starts its pipeline
        /// with <c>UseBrowserAdmission</c>.</summary>
        public IServiceCollection ConfigureStoredTokenAuth()
        {
            return services
                .AddSingleton<BrowserAdmission>()
                .AddSingleton<IAuthTokenStore>(serviceProvider => new LiteDbAuthTokenStore(
                    serviceProvider.SharedDatabase(storage => storage.AuthDbPath)))
                .AddJwtAuthentication<JwtStoreAuthenticationHandler>();
        }

        private IServiceCollection AddJwtAuthentication<THandler>() where THandler : JwtAuthenticationHandlerBase
        {
            services.AddAuthentication(JwtAuthenticationOptions.AuthenticationScheme)
                .AddScheme<JwtAuthenticationOptions, THandler>(JwtAuthenticationOptions.AuthenticationScheme, null);

            return services;
        }

        private IServiceCollection AddJwt(IConfiguration configuration)
        {
            services.AddOptions<JwtSettings>()
                .Bind(configuration.GetSection(SettingsSections.JwtOptionsSection))
                .PostConfigure<IStorageSettings>((settings, storage) =>
                {
                    if (string.IsNullOrWhiteSpace(settings.Key))
                        settings.Key = JwtKeyFile.ReadOrCreate(storage.JwtKeyPath);
                })
                .Validate(SharedSettingsValidator.IsValidJwtSettings, SharedSettingsValidator.InvalidJwtSettingsMessage)
                .ValidateOnStart();

            return services
                .AddSingleton<IJwtSettings>(p => p.GetRequiredService<IOptions<JwtSettings>>().Value)
                .AddSingleton(serviceProvider =>
                {
                    var jwtSettings = serviceProvider.GetRequiredService<IOptions<JwtSettings>>().Value;
                    return new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = jwtSettings.Issuer,
                        ValidAudience = jwtSettings.Issuer,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
                    };
                })
                .AddTransient<IJwtService, JwtService>();
        }
    }
}

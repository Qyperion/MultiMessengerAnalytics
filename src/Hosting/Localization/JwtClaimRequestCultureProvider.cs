using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Hosting.Localization;

public sealed class JwtClaimRequestCultureProvider : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var cultureName = httpContext.User?.FindFirst(CustomClaimTypes.RegionalFormat)?.Value;
        return string.IsNullOrWhiteSpace(cultureName)
            ? NullProviderCultureResult
            : Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(cultureName, InterfaceCulture.Name));
    }
}

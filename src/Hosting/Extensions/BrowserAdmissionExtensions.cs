using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Hosting.Services;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class BrowserAdmissionExtensions
{
    extension(IApplicationBuilder app)
    {
        /// <summary>Call before anything else that answers a request: pages, the circuit, uploads and static files are
        /// all closed to a client the app has not let in.</summary>
        public IApplicationBuilder UseBrowserAdmission()
        {
            var admission = app.ApplicationServices.GetRequiredService<BrowserAdmission>();
            return app.Use(async (context, next) =>
            {
                var isEntry = context.Request.Path == BrowserAdmission.EntryPath;
                var isAdmitted = (isEntry && admission.TryAdmit(context)) || admission.IsAdmitted(context.Request);
                if (!isAdmitted)
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                else if (isEntry)
                    context.Response.Redirect(AppRoutes.Home);
                else
                    await next(context).ConfigureAwait(false);
            });
        }
    }
}

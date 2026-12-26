using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

using MultiMessengerAnalytics.Application.Navigation;

using System.Text;

namespace MultiMessengerAnalytics.Hosting.Extensions;

public static class SharedErrorHandlerExtensions
{
    // Must render when the rest of the app is broken, so the page is inlined with no Razor or static asset dependency.
    private static readonly byte[] ErrorPageBytes = Encoding.UTF8.GetBytes(
        $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{BrowserTitle.AppName}} — Error</title>
            <style>
                body { margin: 0; min-height: 100vh; display: flex; align-items: center; justify-content: center;
                       font-family: -apple-system, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
                       background: #f5f5f5; color: #262626; }
                .card { max-width: 32rem; margin: 1.5rem; padding: 2.5rem; background: #ffffff; border-radius: 8px;
                        box-shadow: 0 1px 4px rgba(0, 0, 0, 0.12); text-align: center; }
                .code { font-size: 3rem; font-weight: 600; color: #cf1322; margin: 0; }
                h1 { font-size: 1.25rem; margin: 0.5rem 0 0.75rem; }
                p { margin: 0 0 1.5rem; color: #595959; line-height: 1.5; }
                a { display: inline-block; padding: 0.5rem 1.25rem; background: #1890ff; color: #ffffff;
                    text-decoration: none; border-radius: 4px; }
            </style>
        </head>
        <body>
            <main class="card">
                <p class="code">500</p>
                <h1>{{BrowserTitle.AppName}}</h1>
                <p>An unexpected error occurred. Please try again.</p>
                <a href="/">Return home</a>
            </main>
        </body>
        </html>
        """);

    extension(WebApplication app)
    {
        public WebApplication UseSharedErrorHandler()
        {
            if (app.Environment.IsDevelopment())
                return app;

            app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.Body.WriteAsync(ErrorPageBytes).ConfigureAwait(false);
            }));

            return app;
        }
    }
}

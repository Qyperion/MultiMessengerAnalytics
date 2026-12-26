using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using MultiMessengerAnalytics.Infrastructure.Logging.Middleware;

using Serilog;
using Serilog.Core;
using Serilog.Events;

using System.Collections.Concurrent;
using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Logging.Middleware;

public sealed class LoggingMiddlewareTests : IDisposable
{
    private readonly RequestLines _lines = new();

    public LoggingMiddlewareTests() => Log.Logger = new LoggerConfiguration().WriteTo.Sink(_lines).CreateLogger();

    public void Dispose() => Log.CloseAndFlush();

    [Fact]
    public async Task APageThatThrows_IsLoggedWithItsAddressAndA500_AndTheExceptionGoesOn()
    {
        // Arrange
        var failure = new InvalidOperationException("a broken page");
        var middleware = new LoggingMiddleware(_ => throw failure);

        // Act
        var request = () => middleware.Invoke(RequestOf("/dialogs/7/statistics"));

        // Assert
        (await request.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
        _lines.Of("/dialogs/7/statistics").Should().ContainSingle().Which.Should().Contain("responded 500");
    }

    [Fact]
    public async Task APageThatAnswers_IsLoggedWithItsOwnStatus()
    {
        // Arrange
        var middleware = new LoggingMiddleware(context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });

        // Act
        await middleware.Invoke(RequestOf("/no-such-page-of-the-test"));

        // Assert
        _lines.Of("/no-such-page-of-the-test").Should().ContainSingle().Which.Should().Contain("responded 404");
    }

    private static DefaultHttpContext RequestOf(string path) => new()
    {
        Request = { Method = HttpMethods.Get, Scheme = Uri.UriSchemeHttp, Host = new HostString("localhost"), Path = path },
    };

    // The logger is one for the process: tests that run beside these write into it too.
    private sealed class RequestLines : ILogEventSink
    {
        private readonly ConcurrentQueue<string> _lines = new();

        public void Emit(LogEvent logEvent) => _lines.Enqueue(logEvent.RenderMessage(CultureInfo.InvariantCulture));

        public IEnumerable<string> Of(string path) => _lines.Where(line => line.Contains(path, StringComparison.Ordinal));
    }
}

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Hosting.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class ContentSecurityPolicyTests
{
    [Fact]
    public void Policy_KeepsScriptsToTheAppItself_AndNeverAllowsInlineScripts()
    {
        // Act
        var directives = ContentSecurityPolicyExtensions.Policy.Split("; ");

        // Assert
        directives.Single(directive => directive.StartsWith("script-src ", StringComparison.Ordinal)).Should().Be("script-src 'self' 'unsafe-eval'");
        directives.Should().Contain("object-src 'none'");
        directives.Where(directive => directive.StartsWith("script-src", StringComparison.Ordinal)).Should()
            .NotContain(directive => directive.Contains("'unsafe-inline'"));
    }

    [Fact]
    public void Policy_AllowsOnlyTheTwoAntDesignHandlers_AmongInlineHandlers()
    {
        // Act
        var directives = ContentSecurityPolicyExtensions.Policy.Split("; ");

        // Assert — the SHA-256 of `event.preventDefault();` (a tab's dragover) and of `event.stopPropagation()` (the "×" of
        // a multi-select tag).
        directives.Single(directive => directive.StartsWith("script-src-attr ", StringComparison.Ordinal)).Should()
            .Be("script-src-attr 'unsafe-hashes' 'sha256-3TGu3MXeXy11eUrHvptBo1UVsvdEkIojBrR41fi1sqM='"
                + " 'sha256-jHF5hTIlMDyGZRAsNK0HO/WFYrwPvI2I1q0o1xKKB6I='");
    }

    [Fact]
    public void Policy_LetsImagesComeOnlyFromTheAppAndDataUris()
    {
        // Act
        var directives = ContentSecurityPolicyExtensions.Policy.Split("; ");

        // Assert
        directives.Should().Contain("img-src 'self' data: blob:");
        directives.Should().Contain("connect-src 'self'");
    }

    [Fact]
    public async Task Pipeline_SendsThePolicy_EvenWhenTheResponseIsClearedOnTheWay()
    {
        // Arrange
        var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());
        app.UseContentSecurityPolicy();
        app.Run(context =>
        {
            context.Response.Clear();
            return Task.CompletedTask;
        });
        var response = new StartingResponseFeature();
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(response);

        // Act
        await app.Build()(context);
        await response.StartAsync();

        // Assert
        context.Response.Headers.ContentSecurityPolicy.ToString().Should().Be(ContentSecurityPolicyExtensions.Policy);
    }

    private sealed class StartingResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = [];

        public override void OnStarting(Func<object, Task> callback, object state) => _onStarting.Add((callback, state));

        public async Task StartAsync()
        {
            foreach (var (callback, state) in _onStarting)
                await callback(state);
        }
    }
}

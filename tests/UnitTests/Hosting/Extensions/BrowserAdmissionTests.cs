using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Services;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class BrowserAdmissionTests
{
    private static readonly Uri Address = new("http://127.0.0.1:47860");

    private readonly BrowserAdmission _admission = new();
    private int _answeredByTheApp;

    [Theory]
    [InlineData("/")]
    [InlineData("/dashboard")]
    [InlineData("/_blazor")]
    [InlineData("/_blazor/negotiate")]
    [InlineData("/import/upload/ticket")]
    [InlineData("/_framework/blazor.web.js")]
    [InlineData("/enter")]
    [InlineData("/enter?ticket=")]
    [InlineData("/enter?ticket=guess")]
    public async Task ARequestOfAClientTheAppHasNotLetIn_IsRefused_WhateverItAsksFor(string target)
    {
        // Act
        var response = await SendAsync(target);

        // Assert
        response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        response.Headers.SetCookie.Should().BeEmpty();
        _answeredByTheApp.Should().Be(0);
    }

    [Fact]
    public async Task TheEntryLink_LetsItsBrowserIn_AndLeadsToAnAddressWithoutTheTicket()
    {
        // Act
        var entry = await SendAsync(_admission.NewEntryLink(Address).PathAndQuery);
        var page = await SendAsync("/dashboard", CookieOf(entry));

        // Assert
        entry.StatusCode.Should().Be(StatusCodes.Status302Found);
        entry.Headers.Location.ToString().Should().Be("/");
        page.StatusCode.Should().Be(StatusCodes.Status200OK);
        _answeredByTheApp.Should().Be(1);
    }

    [Fact]
    public async Task TheCookie_StaysOutOfReachOfScriptsAndOtherSites_AndEndsWithTheBrowser()
    {
        // Act
        var cookie = SetCookieOf(await SendAsync(_admission.NewEntryLink(Address).PathAndQuery));

        // Assert
        cookie.HttpOnly.Should().BeTrue();
        cookie.SameSite.Should().Be(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        cookie.Expires.Should().BeNull();
        cookie.MaxAge.Should().BeNull();
    }

    [Fact]
    public async Task TheEntryLink_WorksOnce_EvenForABrowserAlreadyLetIn()
    {
        // Arrange
        var cookie = CookieOf(await SendAsync(_admission.NewEntryLink(Address).PathAndQuery));
        var link = _admission.NewEntryLink(Address).PathAndQuery;

        // Act
        var opened = await SendAsync(link, cookie);
        var openedByAnother = await SendAsync(link);

        // Assert
        opened.StatusCode.Should().Be(StatusCodes.Status302Found);
        openedByAnother.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task TheCookieOfAnotherRun_OpensNothing()
    {
        // Arrange
        var earlierRun = new BrowserAdmission();
        var cookie = CookieOf(await SendAsync(earlierRun.NewEntryLink(Address).PathAndQuery, admission: earlierRun));

        // Act
        var response = await SendAsync("/", cookie);

        // Assert
        response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    private async Task<HttpResponse> SendAsync(string target, string? cookie = null, BrowserAdmission? admission = null)
    {
        var services = new ServiceCollection().AddSingleton(admission ?? _admission).BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseBrowserAdmission();
        app.Run(_ =>
        {
            _answeredByTheApp++;
            return Task.CompletedTask;
        });

        var uri = new Uri(Address, target);
        var context = new DefaultHttpContext();
        context.Request.Path = uri.AbsolutePath;
        context.Request.QueryString = new QueryString(uri.Query);
        context.Request.Headers.Cookie = cookie;
        await app.Build()(context);
        return context.Response;
    }

    private static SetCookieHeaderValue SetCookieOf(HttpResponse response) =>
        SetCookieHeaderValue.Parse(response.Headers.SetCookie.Should().ContainSingle().Subject);

    private static string CookieOf(HttpResponse response)
    {
        var cookie = SetCookieOf(response);
        return $"{cookie.Name}={cookie.Value}";
    }
}

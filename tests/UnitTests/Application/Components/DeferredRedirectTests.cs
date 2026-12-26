using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components;

public class DeferredRedirectTests
{
    [Fact]
    public void Request_DuringAStaticRender_RedirectsTheResponseAndLeavesNothingForTheFirstRender()
    {
        // Arrange
        var redirect = new DeferredRedirect();
        var httpContext = new DefaultHttpContext();
        var navigation = new TestNavigationManager();

        // Act
        redirect.Request(httpContext, "/login");
        redirect.OnAfterFirstRender(navigation, firstRender: true);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status302Found);
        httpContext.Response.Headers.Location.ToString().Should().Be("/login");
        navigation.Visits.Should().BeEmpty();
    }

    [Fact]
    public void Request_InAnInteractiveRender_NavigatesOnTheFirstRenderOnly_ReplacingTheEntry()
    {
        // Arrange
        var redirect = new DeferredRedirect();
        var navigation = new TestNavigationManager();
        redirect.Request(httpContext: null, "/dialogs/1/loading");

        // Act
        redirect.OnAfterFirstRender(navigation, firstRender: true);
        redirect.OnAfterFirstRender(navigation, firstRender: false);

        // Assert
        navigation.Visits.Should().Equal(("/dialogs/1/loading", false));
        navigation.LastReplace.Should().BeTrue();
    }

    [Fact]
    public void OnAfterFirstRender_WithoutARequest_StaysPut()
    {
        // Arrange
        var redirect = new DeferredRedirect();
        var navigation = new TestNavigationManager();

        // Act
        redirect.OnAfterFirstRender(navigation, firstRender: true);

        // Assert
        navigation.Visits.Should().BeEmpty();
    }
}

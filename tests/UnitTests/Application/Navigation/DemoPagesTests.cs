using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class DemoPagesTests
{
    /// <summary>A new page fails here until someone decides whether the demo's visitors may open it: one that signs in,
    /// changes what is stored or tells of the server goes to the closed ones.</summary>
    [Fact]
    public void EveryPageWithAnAddress_IsEitherOpenOrClosedInTheDemo() =>
        DemoPages.Open.Concat(DemoPages.Closed).Should().OnlyHaveUniqueItems().And.BeEquivalentTo(
            typeof(DemoPages).Assembly.GetTypes().Where(type => type.GetCustomAttributes<RouteAttribute>().Any()));

    [Fact]
    public void APageOfNeitherList_IsClosed() => DemoPages.IsOpen(typeof(DemoPagesTests)).Should().BeFalse();

    [Theory]
    [InlineData(true, typeof(Settings), true)]
    [InlineData(true, typeof(Glossary), false)]
    [InlineData(false, typeof(Settings), false)]
    public void TheRoutes_CloseAPage_OnlyInTheDemo(bool isDemo, Type page, bool expected) =>
        new TestRoutes(isDemo).Closes(page).Should().Be(expected);

    private sealed class TestRoutes : RoutesComponent
    {
        public TestRoutes(bool isDemo) => DemoMode = new DemoMode(isDemo);

        public bool Closes(Type page) => IsClosed(page);
    }
}

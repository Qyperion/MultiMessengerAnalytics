using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public class SettingsLinkTests
{
    [Fact]
    public async Task TheLink_StandsApartFromTheWordsBeforeIt() =>
        (await RenderAsync(typeof(SettingsLink), new() { ["Before"] = " · ", ["Text"] = "Change" }, isDemo: false))
            .Should().Contain($" · <a class=\"settings-link\" href=\"{AppRoutes.StatisticsSettings}\">Change</a>");

    [Fact]
    public async Task InADemo_NothingIsLeftOfTheLink_NorOfWhatSetsItApart() =>
        (await RenderAsync(typeof(SettingsLink), new() { ["Before"] = " · ", ["Text"] = "Change" }, isDemo: true))
            .Should().BeNullOrWhiteSpace();

    [Theory]
    [InlineData(false, "Days start at 04:00 · <a")]
    [InlineData(true, "Days start at 04:00</span>")]
    public async Task AFactWithTheLink_EndsWithItself_WhereThereIsNoLink(bool isDemo, string expected) =>
        (await RenderAsync(typeof(DayStartFact), new() { ["Boundary"] = new DayBoundary(4) }, isDemo)).Should().Contain(expected);

    private static async Task<string> RenderAsync(Type component, Dictionary<string, object> parameters, bool isDemo)
    {
        await using var host = new TabRenderHost(new ScopedAppState(), isDemo);
        return WebUtility.HtmlDecode(await host.RenderAsync(component, parameters, []));
    }
}

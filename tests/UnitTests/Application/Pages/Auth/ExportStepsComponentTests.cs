using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Net;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class ExportStepsComponentTests
{
    private static readonly FileImportPlace Phone = new() { Title = "Phone", Steps = ["Tap **Export**."], Notes = ["Only from a phone."] };
    private static readonly FileImportPlace Browser = new() { Title = "Browser", Steps = ["Press **Export**.", "Choose the file."] };

    [Fact]
    public async Task StepsThatAreTheSameEverywhere_ComeWithoutASwitch()
    {
        // Act
        var html = await RenderAsync(new() { [nameof(ExportStepsComponent.Steps)] = new[] { "Open **Settings**." } });

        // Assert
        html.Should().Contain("<b>Settings</b>").And.NotContain("radiogroup");
    }

    [Fact]
    public async Task StepsThatDifferByPlace_ComeWithASwitch_AndShowTheFirstPlaceAlone()
    {
        // Act
        var html = await RenderAsync(new() { [nameof(ExportStepsComponent.Places)] = new[] { Phone, Browser } });

        // Assert
        html.Should().Contain("radiogroup").And.Contain("Phone").And.Contain("Browser");
        html.Should().Contain("Tap <b").And.Contain("Only from a phone.").And.NotContain("Choose the file.");
    }

    [Fact]
    public void ShowPlace_ShowsItsSteps_AndAPlaceTheNewGuideLacksGivesWayToItsFirst()
    {
        // Arrange
        var component = new TestSteps();
        component.Give(Phone, Browser);

        // Act
        component.Show(Browser.Title);
        var chosen = component.Shown;
        component.Give(Phone);

        // Assert
        chosen.Should().BeSameAs(Browser);
        component.Shown.Should().BeSameAs(Phone);
    }

    private static async Task<string> RenderAsync(Dictionary<string, object> parameters)
    {
        await using var host = new TabRenderHost(new ScopedAppState());
        return WebUtility.HtmlDecode(await host.RenderAsync(typeof(ExportSteps), parameters, []));
    }

    private sealed class TestSteps : ExportStepsComponent
    {
        public FileImportPlace? Shown => ShownPlace;

        public void Give(params FileImportPlace[] places) => Places = places;

        public void Show(string title) => ShowPlace(title);
    }
}

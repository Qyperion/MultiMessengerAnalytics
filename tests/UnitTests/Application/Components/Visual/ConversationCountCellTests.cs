using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class ConversationCountCellTests
{
    [Fact]
    public async Task Render_OfAChatWithItsMessagesKept_PutsTheSavedIconNamedCachedBeforeTheCount()
    {
        // Act
        var html = await RenderAsync(count: 4575, isCached: true);

        // Assert
        html.Should().Contain("fa-hard-drive").And.Contain("aria-label=\"cached\"");
        html.IndexOf("cached-mark", StringComparison.Ordinal).Should().BeLessThan(html.IndexOf("conversation-count", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Render_OfAChatNotKept_ShowsTheCountAlone()
    {
        // Act
        var html = await RenderAsync(count: 4575, isCached: false);

        // Assert
        html.Should().Contain("conversation-count").And.NotContain("cached-mark").And.NotContain("fa-hard-drive");
    }

    private static async Task<string> RenderAsync(int count, bool isCached)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAntDesign();
        services.AddSingleton<IJSRuntime, BrowserlessJsRuntime>();
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(ConversationCountCellComponent.Count)] = count,
                [nameof(ConversationCountCellComponent.IsCached)] = isCached,
            });
            var output = await renderer.RenderComponentAsync<ConversationCountCell>(parameters);
            return output.ToHtmlString();
        });
    }
}

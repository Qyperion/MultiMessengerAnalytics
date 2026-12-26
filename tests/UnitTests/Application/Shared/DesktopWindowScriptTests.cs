using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Shared;

public class DesktopWindowScriptTests
{
    private const string Mac = "MacIntel";
    private const string Windows = "Win32";

    [Theory]
    [InlineData("link.href = 'data:text/csv; charset=utf-8,' + encodeURIComponent('\\ufeffa,ї'); link.click();", "EFBBBF612CD197")]
    [InlineData("link.href = 'data:image/png;base64,iVBORw=='; link.dispatchEvent({ type: 'click' });", "89504E47")]
    [InlineData("link.href = URL.createObjectURL(new Blob(['<svg/>'])); link.click(); URL.revokeObjectURL(link.href);", "3C7376672F3E")]
    public async Task OnMacOs_ALinkToAFile_HandsTheFileToTheApp(string save, string content)
    {
        // Act
        var page = await RunAsync(Mac, $"link.download = 'Графік 1.csv'; {save}");

        // Assert
        page.Sent.Should().ContainSingle().Which.Should().Be(
            new Sent(FileSavingEndpointExtensions.Address, "POST", Uri.EscapeDataString("Графік 1.csv"), content));
        page.Followed.Should().Be(0);
        page.Alerts.Should().Be(0);
    }

    [Theory]
    [InlineData(Mac, "link.href = 'https://example.org/';")]
    [InlineData(Mac, "link.href = '/help'; link.download = 'help.txt';")]
    [InlineData(Windows, "link.href = 'data:text/csv,a'; link.download = 'a.csv';")]
    public async Task AnyOtherLink_AndAnyLinkElsewhere_IsFollowedAsEver(string platform, string link)
    {
        // Act
        var page = await RunAsync(platform, $"{link} link.click(); link.dispatchEvent({{ type: 'click' }});");

        // Assert
        page.Sent.Should().BeEmpty();
        page.Followed.Should().Be(2);
    }

    [Fact]
    public async Task AFileTheAppCouldNotSave_IsToldToTheUser()
    {
        // Act
        var page = await RunAsync(Mac, "answer.ok = false; link.download = 'a.csv'; link.href = 'data:text/csv,a'; link.click();");

        // Assert
        page.Alerts.Should().Be(1);
    }

    [Fact]
    public async Task InABrowser_TheScriptDoesNothing()
    {
        // Act
        var page = await RunAsync(Mac, "link.download = 'a.csv'; link.href = 'data:text/csv,a'; link.click();", isInWindow: false);

        // Assert
        page.Sent.Should().BeEmpty();
        page.Messages.Should().BeEmpty();
        page.Followed.Should().Be(1);
    }

    [Fact]
    public async Task TheWindow_IsToldTheTitle_OnceForEachTitle()
    {
        // Act
        var page = await RunAsync(Windows, "changed(); document.title = 'Sam'; changed(); changed();");

        // Assert
        page.Messages.Should().Equal("title:Home", "title:Sam");
    }

    private sealed record Sent(string Address, string Method, string Name, string Content);

    private sealed record Page(Sent[] Sent, string[] Messages, int Followed, int Alerts);

    private static async Task<Page> RunAsync(string platform, string act, bool isInWindow = true)
    {
        var script = await RepositoryFiles.ReadScriptAsync("desktop-window.js");
        var run = await NodeRunner.RunAsync("--input-type=module", $$"""
            const sent = [], messages = [], answer = { ok: true, status: 500 };
            let followed = 0, alerts = 0, changed;
            console.error = () => {};
            class HTMLElement extends EventTarget {
                attributes = {};
                click() { followed++; }
                dispatchEvent() { followed++; return true; }
                hasAttribute(name) { return name in this.attributes; }
            }
            globalThis.HTMLAnchorElement = class extends HTMLElement {
                get download() { return this.attributes.download ?? ''; }
                set download(name) { this.attributes.download = name; }
            };
            globalThis.window = { external: {{(isInWindow ? "{ sendMessage: message => messages.push(message) }" : "{}")}}, alert: () => alerts++ };
            Object.defineProperty(globalThis, 'navigator', { value: { platform: {{JsonSerializer.Serialize(platform)}} } });
            globalThis.document = { title: 'Home', head: {} };
            globalThis.MutationObserver = class { constructor(handler) { changed = handler; } observe() {} };
            globalThis.fetch = async (address, { method, headers, body }) => {
                const content = Buffer.from(await body.arrayBuffer()).toString('hex').toUpperCase();
                sent.push({ Address: address, Method: method, Name: headers[{{JsonSerializer.Serialize(FileSavingEndpointExtensions.NameHeader)}}], Content: content });
                return answer;
            };
            {{script}}
            const link = new HTMLAnchorElement();
            {{act}}
            await new Promise(resolve => setTimeout(resolve, 20));
            console.log(JSON.stringify({ Sent: sent, Messages: messages, Followed: followed, Alerts: alerts }));
            """, "the script of the desktop window is not run");
        run.ExitCode.Should().Be(0, run.Errors);
        return JsonSerializer.Deserialize<Page>(run.Output) ?? throw new InvalidOperationException("The script said nothing.");
    }
}

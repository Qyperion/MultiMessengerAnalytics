using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;
using MultiMessengerAnalytics.Application.Models.Wrapped;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

/// <summary>Writes a deck as one HTML file that opens in any browser and asks for nothing outside itself.</summary>
public sealed partial class WrappedDeckFile(IServiceProvider services, ILoggerFactory loggerFactory, IWebHostEnvironment environment)
{
    private const string FlagFont = "fonts/TwemojiCountryFlags.woff2";

    // The app's scoped styles, all components in one sheet.
    private const string ScopedStyles = "MultiMessengerAnalytics.Application.styles.css";

    public async Task<string> RenderAsync(string title, WrappedYearData data, IReadOnlyList<WrappedSlideData> slides)
    {
        var parameters = new Dictionary<string, object?>
        {
            [nameof(WrappedDeckDocument.Title)] = title,
            [nameof(WrappedDeckDocument.Data)] = data,
            [nameof(WrappedDeckDocument.Slides)] = slides,
            [nameof(WrappedDeckDocument.Styles)] = await StylesAsync().ConfigureAwait(false),
            [nameof(WrappedDeckDocument.Scripts)] = await ScriptsAsync().ConfigureAwait(false),
        };

        var renderer = new HtmlRenderer(services, loggerFactory);
        await using var _ = renderer.ConfigureAwait(false);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var document = await renderer.RenderComponentAsync<WrappedDeckDocument>(ParameterView.FromDictionary(parameters)).ConfigureAwait(true);
            return document.ToHtmlString();
        }).ConfigureAwait(false);
    }

    // The page's order: the deck's own sheet wins its ties.
    private async Task<IReadOnlyList<string>> StylesAsync()
    {
        string fonts = await ReadTextAsync("css/fonts.css").ConfigureAwait(false);
        string flagFont = Convert.ToBase64String(await ReadAsync(FlagFont).ConfigureAwait(false));
        return
        [
            fonts.Replace($"../{FlagFont}", $"data:font/woff2;base64,{flagFont}", StringComparison.Ordinal),
            await ReadTextAsync("css/wrapped-file.css").ConfigureAwait(false),
            SlideStylesOf(await ReadTextAsync(ScopedStyles).ConfigureAwait(false)),
            await ReadTextAsync("css/wrapped.css").ConfigureAwait(false),
        ];
    }

    private async Task<IReadOnlyList<string>> ScriptsAsync() =>
    [
        await ReadTextAsync("js/regional-format.js").ConfigureAwait(false),
        await ReadTextAsync("js/wrapped-deck.js").ConfigureAwait(false),
        await ReadTextAsync("js/wrapped-file.js").ConfigureAwait(false),
    ];

    /// <summary>The build heads each component's part of the sheet with the path of its source.</summary>
    internal static string SlideStylesOf(string scopedStyles)
    {
        string styles = string.Concat(SlideStyles().Matches(scopedStyles).Select(match => match.Value));
        return styles.Length > 0
            ? styles
            : throw new InvalidOperationException($"{ScopedStyles} holds no styles of the Wrapped slides.");
    }

    [GeneratedRegex(
        @"^/\* /Components/Visual/WrappedSlides/\S+\.css \*/.*?(?=^/\* /\S+\.css \*/|\z)",
        RegexOptions.Multiline | RegexOptions.Singleline, matchTimeoutMilliseconds: 5000)]
    private static partial Regex SlideStyles();

    private async Task<string> ReadTextAsync(string path)
    {
        using var reader = new StreamReader(environment.WebRootFileProvider.GetFileInfo(path).CreateReadStream());
        return await reader.ReadToEndAsync().ConfigureAwait(false);
    }

    private async Task<byte[]> ReadAsync(string path)
    {
        using var stream = environment.WebRootFileProvider.GetFileInfo(path).CreateReadStream();
        using var content = new MemoryStream();
        await stream.CopyToAsync(content).ConfigureAwait(false);
        return content.ToArray();
    }
}

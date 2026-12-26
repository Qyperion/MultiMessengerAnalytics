using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Generation;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>The pictures only a messenger that answers for them shows: photos of people, groups and channels, a sticker
/// in the conversation panel and the preview of an attachment in a group's most reacted media, which a chat of two
/// never fills, as each side reacts once.</summary>
public class LivePicturesTests(SyntheticSessionPage<LiveSession> app) : E2ETest(app), IClassFixture<SyntheticSessionPage<LiveSession>>
{
    /// <summary>A picture the messenger sent, not the drawing the app makes from a name where it has none.</summary>
    private const string Picture = "img[src^=\"data:image/\"]:not([src^=\"data:image/svg\"])";

    [E2ETheory]
    [InlineData("/dialogs")]
    [InlineData("/groups")]
    [InlineData("/channels")]
    public async Task TheList_ShowsTheConversationsPhotos(string list)
    {
        // Act
        await BlazorCircuit.OpenAsync(Page, list);

        // Assert
        await Expect(Page.Locator($"tr.ant-table-row .ant-avatar {Picture}").First).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task TheStatisticsPage_ShowsTheChatsPhoto()
    {
        // Act
        await LiveChats.OpenStatisticsAsync(Page, LiveChats.Named(WalkSubjects.RichChat));

        // Assert
        await Expect(Page.Locator($".ant-avatar {Picture}").First).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task TheConversationPanel_ShowsAStickersPicture()
    {
        // Arrange
        await LiveChats.OpenStatisticsAsync(Page, LiveChats.Named(WalkSubjects.RichChat));
        await StatTree.OpenPathAsync(Page, "Message search");
        var pane = Page.Locator(".ant-tabs-tabpane-active .nested-stats-tabs");
        await pane.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Messages with media" }).ClickAsync();
        // Of the two panes only this one asks for the size of the media.
        var form = Page.Locator(".nested-stats-tabs .ant-tabs-tabpane").Filter(new LocatorFilterOptions
        {
            Has = Page.GetByText("Min media size, MB", new PageGetByTextOptions { Exact = true }),
        });
        await Expect(form).ToBeVisibleAsync();
        var mediaTypes = form.Locator(".ant-form-item:has(label:text-is(\"Contains media types\")) .ant-select");
        await mediaTypes.ClickAsync();
        // The list draws only the options in its view, so it is narrowed to the one asked for first.
        await mediaTypes.Locator("input").FillAsync("Sticker");
        await Page.Locator(".ant-select-dropdown:not(.ant-select-dropdown-hidden)")
            .GetByRole(AriaRole.Option, new LocatorGetByRoleOptions { Name = "Sticker", Exact = true }).ClickAsync();
        await Page.Keyboard.PressAsync("Escape");
        await form.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Search messages" }).ClickAsync();

        // Act
        await form.Locator("button.message-context-link").First.ClickAsync();

        // Assert
        await Expect(Page.Locator($".message-context-drawer #ctx-target img.sticker[src^=\"data:image/\"]")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task TheMostReactedMedia_ShowTheirPreviews()
    {
        // Arrange
        await LiveChats.OpenStatisticsAsync(Page, LiveChats.Named(WorldGenerator.SmallGroupName));

        // Act
        await StatTree.OpenPathAsync(Page, "Engagement", "Reactions");

        // Assert
        await Expect(Page.Locator(".ant-card:has(.ant-card-head-title:text-is(\"Most reacted media\")) img.media-preview[src^=\"data:image/\"]").First)
            .ToBeVisibleAsync();
    }
}

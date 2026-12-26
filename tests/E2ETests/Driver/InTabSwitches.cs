using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Text.Json;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The groups of options inside the open tab — radio buttons, segments and the tab's own strips of tabs — that
/// change what it shows without changing the tab. A group is known by its kind and its options' titles.</summary>
public static class InTabSwitches
{
    private const float PickTimeoutMilliseconds = 15_000;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static async Task<IReadOnlyList<SwitchGroup>> ReadAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return (await page.EvaluateAsync<JsonElement>("() => window.__e2e.switches()")).Deserialize<List<SwitchGroup>>(Json) ?? [];
    }

    /// <summary>Turns every group the tab shows now to each of its other options in turn, holds the page to the
    /// invariants there, then puts the group back.</summary>
    public static async Task EveryPositionAsync(IPage page, PageCheck check, string where)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(check);

        foreach (var group in await ReadAsync(page))
        {
            var original = group.Options.ToList().FindIndex(option => option.Checked);
            for (var index = 0; index < group.Options.Count; index++)
            {
                var option = group.Options[index];
                if (index == original || option.Disabled)
                    continue;

                var at = $"{where} › {group.Title}: {option.Text}";
                if (await PickAsync(page, group.Signature, index))
                    await check.CheckAsync(at);
                else
                    check.Record(new Violation(Invariant.Circuit, at, "the option did not take its click"));
            }

            if (original >= 0 && await PickAsync(page, group.Signature, original))
                await check.SettleAsync();
        }
    }

    /// <returns>False when the group is gone or the option never shows as chosen.</returns>
    private static async Task<bool> PickAsync(IPage page, string signature, int index)
    {
        if (!await page.EvaluateAsync<bool>("([signature, index]) => window.__e2e.pickSwitch(signature, index)", new object[] { signature, index }))
            return false;

        try
        {
            await page.WaitForFunctionAsync(
                "([signature, index]) => window.__e2e.switches().some(group => group.signature === signature && group.options[index].checked)",
                new object[] { signature, index },
                new PageWaitForFunctionOptions { Timeout = PickTimeoutMilliseconds });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }
}

public sealed record SwitchOption(string Text, bool Checked, bool Disabled);

/// <param name="Kind">radio, segmented or tabs.</param>
public sealed record SwitchGroup(string Kind, string Signature, IReadOnlyList<SwitchOption> Options)
{
    public string Title => "“" + string.Join(" | ", Options.Select(option => option.Text)) + "”";
}

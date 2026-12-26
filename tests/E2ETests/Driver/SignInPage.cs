using Microsoft.Playwright;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The sign-in page, driven as a user does: the messenger, the way in, then the phone number, its code and the
/// password, or the files, their owner, the summary and the parts added from it, then the first-run dialog where the
/// session is new.</summary>
public static class SignInPage
{
    public const string Route = "/login";

    /// <summary>Reading a file and writing it as the session's store takes the longest of the sign-in.</summary>
    public const float ImportTimeoutMilliseconds = 120_000;

    private const int ChooseAttempts = 3;
    private const float StepAnswerTimeoutMilliseconds = 10_000;

    // The step answers a choice by reading the file or by turning it down, and leaves the page once the file is read.
    private const string StepAnswered = """
        () => document.querySelector('input.export-file__input') === null
            || document.querySelector('.export-file__reading, .stat-alert[role=alert]') !== null
        """;

    public static async Task WithExportAsync(IPage page, ExportSignIn signIn, FirstRunChoices firstRun)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(firstRun);

        await OpenFileStepAsync(page, signIn.Messenger, signIn.Way);
        await ImportAsync(page, signIn.Files, signIn.Owner);
        foreach (var part in signIn.LaterParts)
        {
            await AddPartButton(page, part.AddLabel).ClickAsync();
            await ImportAsync(page, [part.File], signIn.Owner);
            await Expect(AddPartButton(page, part.AddLabel)).ToHaveCountAsync(0);
        }

        await ContinueButton(page).ClickAsync();
        await FirstRunDialog.CompleteIfAskedAsync(page, firstRun);
    }

    public static async Task WithPhoneAsync(IPage page, PhoneSignIn signIn, FirstRunChoices firstRun)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(firstRun);

        await OpenPhoneStepAsync(page, signIn.Messenger);
        await FinishPhoneSignInAsync(page, signIn, firstRun);
    }

    /// <summary>From the phone step open now: the number, its code, the password where the account asks for one, then
    /// the first-run dialog where the session is new.</summary>
    public static async Task FinishPhoneSignInAsync(IPage page, PhoneSignIn signIn, FirstRunChoices firstRun)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(firstRun);

        await EnterPhoneAsync(page, signIn.Phone);
        await EnterCodeAsync(page, signIn.Code);
        if (signIn.Password is { } password)
            await EnterPasswordAsync(page, password);

        await FirstRunDialog.CompleteIfAskedAsync(page, firstRun);
    }

    /// <summary>Opens the sign-in page and goes to the phone step of the messenger's only way in.</summary>
    public static async Task OpenPhoneStepAsync(IPage page, string messenger)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        await ChoosePhoneStepAsync(page, messenger);
    }

    /// <summary>Goes to the phone step of the messenger from the sign-in page open now.</summary>
    public static async Task ChoosePhoneStepAsync(IPage page, string messenger)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ChoiceCard(page, messenger).ClickAsync();
        await Expect(Field(page, "Phone number")).ToBeVisibleAsync();
    }

    /// <summary>Sends the number from the phone step and waits for the code step.</summary>
    public static async Task EnterPhoneAsync(IPage page, string phone)
    {
        ArgumentNullException.ThrowIfNull(page);

        await Field(page, "Phone number").FillAsync(phone);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Send code" }).ClickAsync();
        await Expect(Field(page, "Code")).ToBeVisibleAsync();
    }

    /// <summary>Types the code key by key into an emptied field, as a person does; the step sends it as soon as it is
    /// complete.</summary>
    public static async Task EnterCodeAsync(IPage page, string code)
    {
        ArgumentNullException.ThrowIfNull(page);

        var field = Field(page, "Code");
        await field.ClearAsync();
        await field.PressSequentiallyAsync(code);
    }

    public static async Task EnterPasswordAsync(IPage page, string password)
    {
        ArgumentNullException.ThrowIfNull(page);

        await Field(page, "Password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Sign in", Exact = true }).ClickAsync();
    }

    /// <summary>The message a step shows under its field when the messenger turns down what was entered.</summary>
    public static ILocator StepError(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".ant-form-item-explain-error");
    }

    /// <summary>Opens the sign-in page and goes to the file step of the messenger.</summary>
    /// <param name="way">The way's title, where the messenger offers more than one.</param>
    public static async Task OpenFileStepAsync(IPage page, string messenger, string? way)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        await ChoiceCard(page, messenger).ClickAsync();
        if (way is not null)
            await ChoiceCard(page, way).ClickAsync();

        await Expect(page.Locator("input.export-file__input")).ToBeAttachedAsync();
    }

    /// <summary>Chooses the files on the file step open now and waits for the summary, picking the owner where the
    /// export does not tell it.</summary>
    public static async Task ImportAsync(IPage page, IReadOnlyList<FilePayload> files, string? owner)
    {
        await ChooseFilesAsync(page, files);
        await FinishImportAsync(page, owner);
    }

    /// <summary>Chooses the files on the file step open now, on the sign-in page or in the dialog of a newer export. The
    /// step reads a choice only once its script has taken the input over, a moment after the step is drawn: files chosen
    /// before that are never sent, so they are chosen again while the step does not answer.</summary>
    public static async Task ChooseFilesAsync(IPage page, IReadOnlyList<FilePayload> files)
    {
        ArgumentNullException.ThrowIfNull(page);

        for (var attempt = 1; ; attempt++)
        {
            await page.Locator("input.export-file__input").SetInputFilesAsync(files);
            try
            {
                await page.WaitForFunctionAsync(StepAnswered, null, new PageWaitForFunctionOptions { Timeout = StepAnswerTimeoutMilliseconds });
                return;
            }
            catch (TimeoutException) when (attempt < ChooseAttempts)
            {
                // The choice was lost: choose again.
            }
        }
    }

    /// <summary>Waits for the summary of the files chosen, picking the owner where the export does not tell it.</summary>
    public static async Task FinishImportAsync(IPage page, string? owner)
    {
        ArgumentNullException.ThrowIfNull(page);

        var imported = Summary(page);
        var ownerQuestion = OwnerQuestion(page);
        await Expect(imported.Or(ownerQuestion)).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = ImportTimeoutMilliseconds });
        if (await ownerQuestion.IsVisibleAsync())
            await ChooseOwnerAsync(page, ownerQuestion, owner);

        await Expect(imported).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = ImportTimeoutMilliseconds });
    }

    /// <summary>Chooses the files on the file step open now and waits for the step to turn them down.</summary>
    /// <returns>The sentence the step answers with.</returns>
    public static async Task<string> RejectAsync(IPage page, IReadOnlyList<FilePayload> files)
    {
        await ChooseFilesAsync(page, files);
        var rejection = page.Locator(".stat-alert[role=alert]");
        await Expect(rejection).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = ImportTimeoutMilliseconds });
        return (await rejection.InnerTextAsync()).Trim();
    }

    /// <summary>The panel that shows what the import took.</summary>
    public static ILocator Summary(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.GetByText("The export is imported", new PageGetByTextOptions { Exact = true });
    }

    /// <summary>A fact of the summary by its term: its value and the note under it.</summary>
    public static ILocator SummaryFact(IPage page, string term)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator($"dt:text-is(\"{term}\") + dd");
    }

    public static ILocator OwnerQuestion(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.GetByRole(AriaRole.Radiogroup, new PageGetByRoleOptions { Name = "Which author are you" });
    }

    /// <summary>The summary's button that adds another part of the export. Its name also holds its icon's glyph.</summary>
    public static ILocator AddPartButton(IPage page, string label)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = label });
    }

    public static ILocator BackLink(IPage page, string text)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator("button.link-button").Filter(new LocatorFilterOptions { HasText = text });
    }

    /// <summary>The rows of the "Continue as" list that carry this account name.</summary>
    public static ILocator SavedAccounts(IPage page, string accountName)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".saved-account__main").Filter(new LocatorFilterOptions
        {
            Has = page.Locator(".saved-account__name", new PageLocatorOptions { HasText = accountName }),
        });
    }

    public static ILocator ContinueButton(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue", Exact = true });
    }

    private static async Task ChooseOwnerAsync(IPage page, ILocator ownerQuestion, string? owner)
    {
        if (owner is null)
            throw new InvalidOperationException("The export does not tell whose it is, and the sign-in names no owner to pick.");

        await ownerQuestion.GetByRole(AriaRole.Radio)
            .Filter(new LocatorFilterOptions { Has = page.Locator($".export-owner__name:text-is(\"{owner}\")") })
            .ClickAsync();
        await ContinueButton(page).ClickAsync();
    }

    private static ILocator Field(IPage page, string label) =>
        page.Locator($".ant-form-item:has(.ant-form-item-label label:text-is(\"{label}\")) input");

    private static ILocator ChoiceCard(IPage page, string title) =>
        page.Locator($"button.sign-in-way:has(.sign-in-way__title:text-is(\"{title}\"))");
}

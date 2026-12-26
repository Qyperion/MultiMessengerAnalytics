namespace MultiMessengerAnalytics.ConversationProvider.MetaExport;

/// <summary>What the file step says alike for both of Meta's exports: either is made in the Accounts Center, the same
/// way.</summary>
internal static class MetaExportGuide
{
    public const string OtherExportFormat = "This export is in HTML. Make it again with the format set to JSON and choose the new archive.";
    public const string NothingInAccount = "Make the export again with Messages selected.";
    public const string NothingInOneChat = "Choose the archive of your whole account.";

    /// <summary>The Accounts Center is the same everywhere: only the way to it and the way back with the file differ.</summary>
    /// <param name="messenger">Whose profile to export, as the Accounts Center names it.</param>
    /// <param name="settingsInBrowser">The step that opens the settings on the messenger's site.</param>
    /// <param name="settingsInApp">The step that opens the settings in the phone app, alike on Android and iPhone.</param>
    public static FileImportPlace[] PlacesOf(string messenger, string settingsInBrowser, string settingsInApp) =>
    [
        new()
        {
            Title = "Browser",
            Steps =
            [
                settingsInBrowser,
                .. ExportOf(messenger),
                "Within 4 days download it from **Available downloads** on the same page, and choose it here without unpacking it.",
            ],
        },
        new()
        {
            Title = "Android or iPhone",
            Steps =
            [
                settingsInApp,
                .. ExportOf(messenger),
                "Within 4 days download it from **Available downloads** on the same page, copy it to this computer and choose it here without unpacking it.",
            ],
        },
    ];

    private static string[] ExportOf(string messenger) =>
    [
        "Open **Accounts Center** (**Meta Account** on some accounts), then **Your information and permissions** and **Export your information**.",
        $"Press **Create export**, choose your {messenger} profile, then **Export to device**.",
        "In **Customize information** leave only **Messages**.",
        "Change the date range to **All time** and the format to **JSON**. The media quality can be **Low**: the app reads only the messages.",
        "Press **Start export** and wait for an email that the archive is ready: from a few minutes to two days.",
    ];
}

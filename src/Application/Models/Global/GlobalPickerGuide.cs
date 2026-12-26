using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="SettingsLink">Where the step's link leads; null for a step without one.</param>
public sealed record HowItWorksStep(Icon Icon, string Kicker, string Title, string Text, string? SettingsLink = null);

/// <summary>What the Global picker says of a run before it starts: its steps, what later runs do and which chats are off
/// by default.</summary>
public static class GlobalPickerGuide
{
    /// <param name="serviceChatOf">The messenger whose own accounts write to the user; null when it has none.</param>
    public static string OffByDefault(bool botsOff, string? serviceChatOf, string ownChatName) => (botsOff, serviceChatOf) switch
    {
        (true, { } messenger) => $"Bots, the {messenger} service chat and {ownChatName} are off by default.",
        (false, { } messenger) => $"The {messenger} service chat and {ownChatName} are off by default.",
        (true, null) => $"Bots and {ownChatName} are off by default.",
        (false, null) => $"{ownChatName} is off by default.",
    };

    public static string LaterRuns(GlobalRunWording wording, bool cachesMessages) => (wording.Downloads, cachesMessages) switch
    {
        (false, _) => "Each chat is read from the imported export; later runs refresh only what changed.",
        (true, true) => "Each chat is downloaded once; later runs fetch only what changed.",
        (true, false) => "Each chat is downloaded and summarized; later runs skip the chats whose summary is still current.",
    };

    /// <param name="isFirstRun">Only a first run's time is the time of the steps: a later selection is mostly up to date.</param>
    /// <param name="estimate">Null while the chats' messages are still being counted.</param>
    public static IReadOnlyList<HowItWorksStep> HowItWorks(
        GlobalRunWording wording, bool cachesMessages, bool isFirstRun, GlobalDownloadEstimate? estimate, string messengerName)
    {
        if (!wording.Downloads)
            return [ReadTheExport, Summarize, LaterRunsRefresh];

        var download = new HowItWorksStep(Fas.Download,
            isFirstRun && estimate is not { TellsTime: false } ? $"Step 1 · {HowLong(estimate)}" : "Step 1",
            cachesMessages ? "Download once" : "Download",
            $"Every chat you pick is downloaded. {messengerName} limits how fast, so the first run takes a while — browse " +
            "other pages meanwhile, or stop and resume later.");

        var downloadsAgain = GlobalStartCard.DownloadsAgain;
        return
        [
            download,
            Summarize,
            cachesMessages
                ? OpensFromThisComputer
                : new(downloadsAgain.Icon, Afterwards, downloadsAgain.Title, downloadsAgain.Text, downloadsAgain.SettingsLink),
        ];
    }

    private static string HowLong(GlobalDownloadEstimate? estimate) =>
        estimate is { EstimatedDuration: var duration } ? GlobalDownloadEstimate.HowLong(duration) : "counting messages";

    private const string Afterwards = "Afterwards";

    private static readonly HowItWorksStep Summarize = new(Fas.Calculator,
        "Step 2 · on this computer",
        "Summarize",
        "Each chat is counted here, one at a time. Global statistics keeps a compact summary of it and puts the chats side by side.");

    private static readonly HowItWorksStep OpensFromThisComputer = new(Fas.HardDrive,
        Afterwards,
        "Chats open from this computer",
        GlobalStartCard.OpensWithoutDownloadingAgain);

    private static readonly HowItWorksStep ReadTheExport = new(Fas.FileImport,
        "Step 1 · nothing to download",
        "Read the export",
        GlobalStartCard.ReadFromTheExport);

    private static readonly HowItWorksStep LaterRunsRefresh = new(Fas.ArrowsRotate,
        Afterwards,
        "Later runs refresh what changed",
        "A run summarizes again only the chats that a newer export or a change of settings made out of date.");
}

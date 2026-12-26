using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.Application.Services.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

public class DialogWrappedComponent : AppStateComponent
{
    // Route-bound: every @page template declares the segment.
    [Parameter] public string DialogId { get; set; } = default!;
    [Parameter] public int? Year { get; set; }

    [Inject] protected IWrappedBuilder Builder { get; set; } = default!;
    [Inject] protected PeriodSliceService PeriodSliceService { get; set; } = default!;
    [Inject] protected WrappedDeckFile DeckFile { get; set; } = default!;

    protected DtoDialog? Dialog => AppState.Dialogs.FirstOrDefault(x => x.Id == DialogId);
    protected DialogAnalysisResult? Statistics => AppState.Residency.GetStatistics(DialogId);

    protected override StateTopic SubscribedTopics => StateTopic.Statistics;

    protected WrappedYearData? WrappedData { get; private set; }
    protected int CurrentYear { get; private set; }

    // Outlives WrappedData while another year's slice is computed, so the year chips stay in place.
    protected IReadOnlyList<int> AvailableYears { get; private set; } = [];

    protected IReadOnlyList<WrappedSlideData> Slides { get; private set; } = [];
    protected IReadOnlyList<WrappedProgressSection> ProgressSections { get; private set; } = [];

    /// <summary>Null until the year's slice is in.</summary>
    protected WrappedDeckLinks? DeckLinks { get; private set; }

    /// <summary>Null until the year's slice is in.</summary>
    protected ConversationSource? ContextSource { get; private set; }

    protected ConversationTarget? ContextTarget { get; private set; }
    private (string DialogId, int Year, bool ShowCommonWords)? _slidesCacheKey;
    private readonly SupersedingRun _build = new();

    protected int CurrentIndex { get; private set; }
    protected ElementReference DeckRef;
    private bool _focusOnNextRender;
    private bool _isSaving;

    // Every hop carries the statistics page's tab query, so leaving the deck returns to the tab it came from.
    private string WithReturnState(string route) => AppRoutes.WithQueryOf(route, Navigation.Uri);

    protected string StatisticsUrl => WithReturnState(AppRoutes.DialogStatistics(DialogId));

    protected string YearUrl(int year) => WithReturnState(AppRoutes.DialogWrapped(DialogId, year));

    protected string? PageClass => Statistics is { } statistics ? WrappedColors.PageClassOf(statistics.DialogKind) : null;

    protected string PageStyle => WrappedColors.PageStyleOf(WrappedData);

    protected override async Task OnParametersSetAsync()
    {
        // As on the statistics page: a load that ends behind the deck would take the chat the next year is told from.
        AppState.Residency.KeepOpen(this, DialogId);

        if (Statistics is not { } statistics)
        {
            Navigation.NavigateTo(WithReturnState(AppRoutes.DialogLoading(DialogId)));
            return;
        }

        if (AppState.OwnerUserId is not { } ownerId)
        {
            Navigation.NavigateTo(StatisticsUrl, replace: true);
            return;
        }

        CurrentYear = Year is { } requested && AnalysisPeriod.CanBeYear(requested)
            ? requested
            : PickDefaultYear(statistics, ownerId, AppState.CalendarToday.Year);

        bool showCommonWords = AppState.Settings.HasFlag(UserSettings.ShowCommonWords);
        var slidesCacheKey = (DialogId, CurrentYear, showCommonWords);
        if (_slidesCacheKey == slidesCacheKey)
            return;

        _slidesCacheKey = slidesCacheKey;
        ResetDeck();

        // A year picked while the previous one is still computed supersedes it.
        int year = CurrentYear;
        if (await BuildYearAsync(statistics, year, ownerId, showCommonWords) is { } built)
            ShowYear(statistics, built.YearSlice, built.Data, year, ownerId);
    }

    private void ResetDeck()
    {
        WrappedData = null;
        Slides = [];
        ProgressSections = [];
        DeckLinks = null;
        ContextSource = null;
        ContextTarget = null;
    }

    /// <summary>Null when a newer year or the deck's closing superseded this build.</summary>
    private async Task<(DialogAnalysisResult? YearSlice, WrappedYearData Data)?> BuildYearAsync(
        DialogAnalysisResult statistics, int year, string ownerId, bool showCommonWords)
    {
        var today = AppState.StatisticsTodayOf(statistics);
        bool historyGoesOn = AppState.HistoryGoesOn;
        var settings = AppState.StatisticsSettings;
        string recipientName = RecipientName(statistics);
        var (completed, built) = await _build.RunAsync(async token =>
        {
            var slice = await PeriodSliceService.GetSliceAsync(statistics, AnalysisPeriod.OfYear(year), today, settings, token);
            var data = await Task.Run(
                () => Builder.Build(statistics, slice, ownerId, recipientName, year, showCommonWords), token);
            return (YearSlice: slice, Data: data with
            {
                CoveredTo = year == today.Year ? today.ToDateTime(TimeOnly.MinValue) : null,
                HistoryGoesOn = historyGoesOn,
            });
        });
        return completed ? built : null;
    }

    private void ShowYear(DialogAnalysisResult statistics, DialogAnalysisResult? yearSlice, WrappedYearData builtData, int year, string ownerId)
    {
        var colorMap = yearSlice is null ? null : ColorMapOf(statistics, yearSlice);
        var wrappedData = builtData with
        {
            MessengerName = AppState.Services.MessengerName,
            MemberColors = colorMap is not null && statistics.DialogKind == DialogKind.Group
                ? WrappedColors.DeckColorsOf(colorMap, ownerId)
                : builtData.MemberColors,
        };
        WrappedData = wrappedData;
        AvailableYears = wrappedData.AvailableYears;
        Slides = WrappedSlidePlanner.Plan(wrappedData);
        ProgressSections = WrappedProgressSection.Of(Slides);
        if (yearSlice is not null && colorMap is not null)
        {
            DeckLinks = LinksOf(statistics, yearSlice, year, wrappedData.AvailableYears);
            ContextSource = ConversationSource.Of(
                yearSlice, colorMap, ownerId, withinPeriod: true,
                RosterNames.Build(statistics.Users, AppState.Residency.GetNamedPeople(DialogId)));
        }

        CurrentIndex = 0;
        _focusOnNextRender = true;
    }

    private WrappedDeckLinks LinksOf(DialogAnalysisResult history, DialogAnalysisResult yearSlice, int year, IReadOnlyList<int> availableYears)
    {
        var visibleTabs = DialogStatTabs.VisibleFor(
            history, AppState.OwnerUserId, AppState.Settings.HasFlag(UserSettings.ShowDebugTab));
        var simpleRow = AppState.Settings.HasFlag(UserSettings.SimpleView) ? new StatTabRow(visibleTabs, DialogStatTabs.SimpleView) : null;
        return new WrappedDeckLinks(DialogId, visibleTabs, simpleRow, year, yearSlice.Messages, this, OpenContext)
        {
            StatisticsHref = StatisticsUrl,
            OtherYear = OtherYearOf(year, availableYears) is { } other ? new WrappedLink(YearUrl(other), $"{other} →") : null,
            Replay = new EventCallback(this, () => GoToSlide(0)),
        };
    }

    protected static int? OtherYearOf(int year, IReadOnlyList<int> availableYears) =>
        availableYears.Where(other => other < year).Select(other => (int?)other).Max()
        ?? availableYears.Where(other => other > year).Select(other => (int?)other).Min();

    private static IReadOnlyDictionary<string, string> ColorMapOf(DialogAnalysisResult history, DialogAnalysisResult yearSlice) =>
        new GroupPresentationContext(yearSlice).UserColorMapKeeping(new GroupPresentationContext(history).UserColorMap);

    protected void OpenContext(ConversationTarget target) => ContextTarget = target;

    protected void CloseContext()
    {
        ContextTarget = null;
        _focusOnNextRender = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
            await JsInvoker.AttachWrappedDeck(DeckRef);

        if (!_focusOnNextRender)
            return;

        _focusOnNextRender = false;
        try
        {
            await DeckRef.FocusAsync();
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException)
        {
            // Element may have unmounted between render and focus attempt.
        }
    }

    public override void Dispose()
    {
        // A year build already inside the builder runs to its end, but its result never lands on the closed deck.
        _build.Cancel();
        AppState.Residency.ReleaseOpen(this);
        base.Dispose();
    }

    /// <summary>Closes the conversation panel too: it belongs to the slide that opened it.</summary>
    protected void GoToSlide(int index)
    {
        CurrentIndex = Math.Clamp(index, 0, Math.Max(Slides.Count - 1, 0));
        ContextTarget = null;
    }

    protected void GoToPreviousSlide() => GoToSlide(CurrentIndex - 1);

    protected void GoToNextSlide() => GoToSlide(CurrentIndex + 1);

    protected void HandleKeyDown(KeyboardEventArgs e)
    {
        // The panel has no mask, so the deck keeps the focus and swallows every key: Esc closes the panel here.
        if (ContextTarget is not null)
        {
            if (e.Key == "Escape")
                CloseContext();
            return;
        }

        switch (e.Key)
        {
            case "ArrowLeft":
            case "PageUp":
                GoToPreviousSlide();
                break;
            case "ArrowRight":
            case "PageDown":
            case " ":
            case "Spacebar":
            case "Enter":
                GoToNextSlide();
                break;
            case "Home":
                GoToSlide(0);
                break;
            case "End":
                GoToSlide(Slides.Count - 1);
                break;
            case "Escape":
                Navigation.NavigateTo(StatisticsUrl);
                break;
        }
    }

    protected const string SaveHint =
        "Saves this Year Wrapped as one HTML file in your Downloads folder. It names the people and quotes their messages.";

    protected async Task SaveDeckAsync()
    {
        if (_isSaving || WrappedData is not { } data)
            return;

        _isSaving = true;
        try
        {
            string html = await DeckFile.RenderAsync(BrowserTitle.Of(TabName), data, Slides);
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(html));

            var fileName = string.Create(CultureInfo.InvariantCulture, $"dialog_{DialogId}_wrapped_{data.Year}_{DateTime.Now:yyyyMMdd_HHmmss}.html");
            await JsInvoker.DownloadFileStream(fileName, "text/html", stream);

            await NotifyAsync($"Saved {fileName}.", AntDesign.NotificationType.Success);
        }
        // The page sits outside the error boundary, so an exception escaping a click handler would end the circuit.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Saving the Year Wrapped of {DialogId} failed", DialogId);
            await NotifyAsync("Year Wrapped was not saved. Try again.", AntDesign.NotificationType.Error);
        }
        finally
        {
            _isSaving = false;
        }
    }

    protected string? TabName => Statistics is { } statistics && CurrentYear > 0
        ? string.Create(CultureInfo.InvariantCulture, $"{RecipientName(statistics)} · {CurrentYear} Wrapped")
        : null;

    private string RecipientName(DialogAnalysisResult statistics) => statistics.DialogKind == DialogKind.Group
        ? statistics.TargetDialogName
        : SavedMessages.Is(statistics, AppState.OwnerUserId) ? AppState.Services.OwnChatName
        : Dialog?.Recipient is { } recipient ? MemberDisplayName.Of(recipient) : "this chat";

    /// <summary>The last finished year, else the current one. A group opens on the owner's last such year: others may
    /// have kept writing after the owner went quiet.</summary>
    /// <param name="currentYear">By the calendar: the year an old export ends in finished long ago.</param>
    protected static int PickDefaultYear(DialogAnalysisResult statistics, string ownerUserId, int currentYear)
    {
        var dayBoundary = statistics.Configuration.DayBoundary;
        int? LastFinishedYear(IEnumerable<Message> messages) => messages
            .Select(message => dayBoundary.DayOf(message.Date).Year)
            .Where(year => year < currentYear)
            .Select(year => (int?)year)
            .Max();

        if (statistics.DialogKind == DialogKind.Group
            && LastFinishedYear(statistics.Messages.Where(message => message.FromId == ownerUserId)) is { } ownerYear)
            return ownerYear;

        return LastFinishedYear(statistics.AuthoredMessages) ?? currentYear;
    }
}

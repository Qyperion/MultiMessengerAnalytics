using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public sealed record ComparedChatOption(string Key, string Name, string Color);

public class ComparedChatsCardComponent : ComponentBase
{
    // The Chats tab always passes its own context, so the card colors chats as the rest of the page does.
    [Parameter, EditorRequired] public GlobalPresentationContext Presentation { get; set; } = default!;

    [Parameter, EditorRequired] public MetricHelpContext Help { get; set; } = default!;

    /// <summary>The calendar's.</summary>
    [Parameter, EditorRequired] public DateOnly Today { get; set; }

    /// <summary>Empty is the default pair.</summary>
    [Parameter] public IReadOnlyList<string> CompareKeys { get; set; } = [];

    [Parameter] public EventCallback<IReadOnlyList<string>> CompareKeysChanged { get; set; }

    /// <summary>The default first chat, until the chats are picked.</summary>
    [CascadingParameter(Name = CascadeNames.HighlightedChatId)]
    public string? HighlightedChatId { get; set; }

    protected ComparedChats? Comparison { get; private set; }

    protected bool CanAddChat => _keysWithNextChat is not null;

    private IReadOnlyList<ComparedChatOption> _options = [];
    private IReadOnlyList<string>? _keysWithNextChat;
    private ApexChartOptions<ComparedChatsMonth>? _chartOptions;
    private IReadOnlyList<ApexChartOptions<ComparedChatsMonth>>? _rowOptions;

    private GlobalPresentationContext? _shownPresentation;
    private string? _shownKeys;
    private string? _shownHighlight;
    private int _presentationVersion;

    protected override void OnParametersSet()
    {
        var keys = ComparedChatsSelection.ToQueryValue(CompareKeys);
        bool presentationChanged = !ReferenceEquals(_shownPresentation, Presentation);
        if (!presentationChanged && keys == _shownKeys && HighlightedChatId == _shownHighlight)
            return;

        if (presentationChanged)
        {
            _presentationVersion++;
            _options = [.. Presentation.RankedChats.Select(row => new ComparedChatOption(
                GlobalPresentationContext.ChatKey(row),
                Presentation.ChatNames.Of(row),
                Presentation.ColorFor(row)))];
        }

        _shownPresentation = Presentation;
        _shownKeys = keys;
        _shownHighlight = HighlightedChatId;
        Show(ComparedChatsSelection.Resolve(Presentation.Result, CompareKeys, HighlightedChatId));
    }

    private void Show(IReadOnlyList<string>? keys)
    {
        Comparison = keys is null ? null : ComparedChats.For(Presentation, keys, Help.Configuration.DayBoundary, Today);
        _keysWithNextChat = keys is null ? null : ComparedChatsSelection.WithNextChat(Presentation.Result, keys);
        _chartOptions = null;
        _rowOptions = null;
    }

    protected IReadOnlyList<ComparedChatOption> OptionsFor(ComparedChats comparison, int index) =>
        [.. _options.Where(option => !OtherKeys(comparison, index).Contains(option.Key))];

    private static IEnumerable<string> OtherKeys(ComparedChats comparison, int index) =>
        comparison.Chats.Where((_, position) => position != index).Select(chat => chat.Key);

    private static IReadOnlyList<string> KeysOf(ComparedChats comparison) => [.. comparison.Chats.Select(chat => chat.Key)];

    protected static bool CanRemoveChats(ComparedChats comparison) => comparison.Chats.Count > ComparedChats.MinCount;

    protected static string PickerStyle(ComparedChats comparison) =>
        GlobalChatSelect.WidthStyle(CanRemoveChats(comparison) ? NarrowPickerWidthPx : GlobalChatSelect.WidthPx);

    /// <summary>Leaves room for five pickers, their remove buttons and "Add chat" in the card head at 1920 px.</summary>
    private const int NarrowPickerWidthPx = 200;

    protected Task ChooseAsync(int index, string? key)
    {
        if (Comparison is not { } shown || string.IsNullOrEmpty(key) || shown.Chats.Any(chat => chat.Key == key))
            return Task.CompletedTask;

        return ShowPickedAsync([.. shown.Chats.Select((chat, position) => position == index ? key : chat.Key)]);
    }

    protected Task AddChatAsync() =>
        _keysWithNextChat is { } keys ? ShowPickedAsync(keys) : Task.CompletedTask;

    protected Task RemoveChatAsync(int index) =>
        Comparison is { } shown && ComparedChatsSelection.Without(KeysOf(shown), index) is { } keys
            ? ShowPickedAsync(keys)
            : Task.CompletedTask;

    // The card shows the picked chats at once rather than waiting for the page to hand them back: a Select rendered with
    // a stale Value raises ValueChanged with it and would undo the pick.
    private Task ShowPickedAsync(IReadOnlyList<string> keys)
    {
        Show(keys);
        _shownKeys = ComparedChatsSelection.ToQueryValue(keys);
        return CompareKeysChanged.InvokeAsync(keys);
    }

    /// <summary>A picker keeps the options it was created with, so it is re-created whenever another chat changes.</summary>
    protected string PickerKey(ComparedChats comparison, int index) =>
        string.Create(CultureInfo.InvariantCulture, $"{index}-{string.Join('-', OtherKeys(comparison, index))}-{_presentationVersion}");

    /// <summary>Blazor-ApexCharts draws a chart's series once, on creation, so the chats are part of the key.</summary>
    protected string ChartKey(ComparedChats comparison) =>
        string.Create(CultureInfo.InvariantCulture, $"compared-chats-{string.Join('-', comparison.Chats.Select(chat => chat.Key))}-{_presentationVersion}");

    /// <summary>Any change of the chats may move the shared time axis, so every row is redrawn with it.</summary>
    protected string RowKey(ComparedChats comparison, int index) => string.Create(CultureInfo.InvariantCulture, $"{ChartKey(comparison)}-{index}");

    protected static bool HasChatRows(ComparedChats comparison) => comparison.Chats.Count > ComparedChats.MinCount;

    protected static bool NamesPeriods(ComparedChats comparison, int index) => index == comparison.Chats.Count - 1;

    protected ApexChartOptions<ComparedChatsMonth> ChartOptionsFor(ComparedChats comparison) =>
        _chartOptions ??= BuildChartOptions(comparison);

    protected ApexChartOptions<ComparedChatsMonth> RowOptionsFor(ComparedChats comparison, int index) =>
        (_rowOptions ??= BuildRowOptions(comparison))[index];

    private static ApexChartOptions<ComparedChatsMonth> BuildChartOptions(ComparedChats comparison)
    {
        var options = CreateChartOptions<ComparedChatsMonth>(
            colors: [.. comparison.Chats.Select(chat => chat.Color)],
            yAxisTitle: "Messages");
        options.Stroke = new Stroke { Curve = Curve.Straight, Width = 2 };
        StartValueAxisAtZero(options);
        UseSparsePeriodLabels(options, comparison.Months.Count, ActivityChartGrouping.Month);
        return MarkPartialPeriods(options, comparison.PartialMonths);
    }

    private List<ApexChartOptions<ComparedChatsMonth>> BuildRowOptions(ComparedChats comparison) =>
    [
        .. comparison.Chats.Select((chat, index) => MarkPartialPeriods(
            CreatePeriodRowOptions<ComparedChatsMonth>(
                chat.Color, ChartKey(comparison), comparison.Months.Count, ActivityChartGrouping.Month, NamesPeriods(comparison, index)),
            comparison.PartialMonths)),
    ];

    protected static string? LargestClass(ComparedChatsCell cell) => cell.IsLargest ? "compared-chats__largest" : null;
}

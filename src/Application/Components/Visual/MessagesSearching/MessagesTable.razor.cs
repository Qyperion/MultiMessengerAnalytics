using AntDesign.TableModels;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class MessagesTableComponent : ComponentBase
{
    public const string ShowMoreText = "Show more";
    public const string ShowLessText = "Show less";

    protected const string ContextColumnWidth = "120";

    private readonly HashSet<MessageViewModel> _expanded = new(ReferenceEqualityComparer.Instance);

    /// <summary>What the analysis the messages come from knows about them.</summary>
    [Parameter] public SourceData KnownData { get; set; } = SourceData.All;

    /// <summary>False where audio and video calls are not told apart, so a call has no type to show.</summary>
    protected bool TellsCallKinds => KnownData.HasFlag(SourceData.CallKinds);

    /// <summary>False where the source keeps no length of a call, so a length column would read empty throughout.</summary>
    protected bool TellsCallDurations => KnownData.HasFlag(SourceData.CallDurations);

    /// <summary>False where files come without a size, so a size column would read zero throughout.</summary>
    protected bool TellsMediaDetails => KnownData.HasFlag(SourceData.MediaDetails);

    [Parameter, EditorRequired]
    public MessagesTableKind Kind { get; set; }

    [Parameter]
    public IReadOnlyList<MessageViewModel> Messages { get; set; } = [];

    [Parameter]
    public int Total { get; set; }

    [Parameter]
    public int PageIndex { get; set; } = 1;

    [Parameter]
    public int PageSize { get; set; } = StatisticsDisplayConstants.Messages.PageSize;

    /// <summary>Handed to the table as is: wrapped here, this component would re-render with its stale page index,
    /// which the table takes for a page change and snaps paging back to the first page.</summary>
    [Parameter]
    public EventCallback<QueryModel<MessageViewModel>> OnQueryChange { get; set; }

    [Parameter]
    public EventCallback<MessageViewModel> OnShowContext { get; set; }

    [Parameter]
    public string ContextLinkText { get; set; } = MessageContextLinkComponent.ShowInChatText;

    [Parameter]
    public MessageViewModel? ContextMessage { get; set; }

    /// <summary>Singular; the plural adds an "s".</summary>
    [Parameter]
    public string ItemNoun { get; set; } = "message";

    [Parameter]
    public bool ShowsSender { get; set; } = true;

    /// <summary>The types of calls the searched analysis has.</summary>
    [Parameter]
    public IReadOnlyList<CallType> CallTypes { get; set; } = [];

    /// <summary>A group call has no outcome, so a column of them would read empty throughout.</summary>
    protected bool ShowsOutcomes => CallTypes.Any(type => type != CallType.GroupCall);

    [Parameter]
    public string SenderTitle { get; set; } = SearchNoun.Message.SenderTitle;

    protected bool HasContextColumn => OnShowContext.HasDelegate;

    protected string FoundCaption => $"{NumberFormat.Quantity(Total, ItemNoun)} found";

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        _expanded.IntersectWith(Messages);
    }

    protected string? RowClassName(RowData<MessageViewModel> row) =>
        ContextMessage is not null && EqualityComparer<MessageViewModel>.Default.Equals(row.Data, ContextMessage)
            ? "message-context-row"
            : null;

    protected static HitText TextOf(MessageViewModel message) => HitText.Of(message.TextSegments);

    protected bool IsExpanded(MessageViewModel message) => _expanded.Contains(message);

    protected void ToggleExpanded(MessageViewModel message)
    {
        if (!_expanded.Remove(message))
            _expanded.Add(message);
    }

    protected static string TextClass(HitText text, bool expanded) =>
        text.IsCollapsible && !expanded ? "hit-text collapsed" : "hit-text";

    protected static string ToggleLabel(bool expanded) => expanded ? ShowLessText : ShowMoreText;
}

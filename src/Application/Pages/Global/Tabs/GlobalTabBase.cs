using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

/// <summary>Deliberately not a <c>StatisticsTabBase</c>: that base is participant-centric.</summary>
public abstract class GlobalTabBase : AnalysisTabBase
{
    [Parameter] public GlobalAnalysisResult Result { get; set; } = default!;

    [Parameter] public DialogKind Scope { get; set; } = DialogKind.Private;

    protected bool IsGroup => Scope == DialogKind.Group;

    protected static string DrillThrough(string chatKey) => GlobalPresentationContext.DrillThrough(chatKey);

    /// <summary>The UserId of a ranked chat's row holds its chat key.</summary>
    internal static string? ChatLink(GroupBreakdownRow row) =>
        !row.IsOthers && row.UserId is { } chatKey ? DrillThrough(chatKey) : null;

    protected override bool Tells(SourceData data) => Result.Tells(data);

    protected override string NarrowerSourceName => MissingDataNotes.SomeChatsSource;

    protected override bool SaysApartWhatTheProviderNeverTells => true;

    /// <summary>Whether the scope's chats would count calls, known or not.</summary>
    protected bool CountsCalls => ChatSummary.CountsCalls(Scope);

    protected bool HasCalls => CountsCalls && Tells(SourceData.Calls);

    protected bool TellsSeconds => Tells(SourceData.Seconds);

    // Positional: Me, Partners, All — the same mapping on every chart of the three scopes.
    protected static readonly IReadOnlyList<string> ScopeColors =
        [UserColorsPalette.Primary, UserColorsPalette.Secondary, UserColorsPalette.Aggregate];

    /// <summary>In groups the other members write nearly everything, so "All" would draw their line a second time: it
    /// waits in the legend.</summary>
    protected bool StartsHidden(string scopeName) => IsGroup && scopeName == GlobalScopeNames.All;

    protected string FormatGap(TimeSpan? gap) => gap.FormatTurnGap(Tells(SourceData.Seconds));

    private (DtoDialog[] Dialogs, string? OwnerUserId, IReadOnlySet<string> ServiceAccountIds, IReadOnlySet<string> Keys)? _nonHumanChats;

    /// <summary>Cached per list reference: only a refresh, which replaces the list, sets bot flags.</summary>
    protected IReadOnlySet<string> NonHumanChatKeys
    {
        get
        {
            var dialogs = AppState.Dialogs;
            var ownerUserId = AppState.OwnerUserId;
            var serviceAccountIds = AppState.Services.ServiceAccountIds;
            if (_nonHumanChats is { } built && ReferenceEquals(built.Dialogs, dialogs) && built.OwnerUserId == ownerUserId
                && ReferenceEquals(built.ServiceAccountIds, serviceAccountIds))
                return built.Keys;

            var keys = NonHumanChats.ChatKeys(dialogs, ownerUserId, serviceAccountIds);
            _nonHumanChats = (dialogs, ownerUserId, serviceAccountIds, keys);
            return keys;
        }
    }

    [CascadingParameter(Name = CascadeNames.HighlightedChatId)]
    protected string? HighlightedChatId { get; set; }

    protected int TopChats => AppState.StatisticsSettings.EffectiveGlobalTopChats;

    protected StatisticsConfiguration Configuration =>
        AppState.StatisticsSettings.ToConfiguration();

    protected string DayLabel(DateTime moment) => DateFormat.Day(Configuration.DayBoundary.DayOf(moment));

    protected override MetricHelpContext HelpContext => MetricHelpContext.Of(Configuration, Result.Options);

    // Data flows in via Result; the shown tab re-renders whenever the page does.
    protected override StateTopic SubscribedTopics => StateTopic.None;

    private GlobalPresentationContext? _presentation;
    private int _derivedValuesVersion;

    protected GlobalPresentationContext Presentation => _presentation ??= new GlobalPresentationContext(Result);

    // A GlobalTopChats or common-words change brings no new Result, but the page's Settings subscription re-passes
    // parameters, so the values derived under the old choice drop then.
    protected override object DerivedFrom => (Result, TopChats, ShowCommonWords);

    protected override void OnDerivedValuesDropped()
    {
        _presentation = null;
        _derivedValuesVersion++;
    }

    /// <summary>Blazor-ApexCharts draws a series only on creation, and a scope switch reuses the tab instance, so
    /// the key changes with every drop of the derived values.</summary>
    protected string ChartKey(string chart) => string.Create(CultureInfo.InvariantCulture, $"{chart}-{_derivedValuesVersion}");
}

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.Application.Pages;

/// <summary>Participant logic stays in <see cref="StatisticTabs.StatisticsTabBase"/>; the channel and Global tab bases
/// are its siblings, not subclasses.</summary>
public abstract class AnalysisTabBase : AppStateComponent
{
    protected abstract MetricHelpContext HelpContext { get; }

    protected string HintOf(MetricKey key) => MetricHelp.Hint(key, HelpContext);

    protected static string? SettingsHrefOf(MetricKey key) => MetricHelp.SettingsHref(key);

    /// <summary>Display-only: the analysis keeps every word.</summary>
    protected bool ShowCommonWords => AppState.Settings.HasFlag(UserSettings.ShowCommonWords);

    /// <summary>Whether the shown analysis knows this about its messages.</summary>
    protected abstract bool Tells(SourceData data);

    /// <summary>Rows or columns a table has only under a condition.</summary>
    protected static T[] ShownIf<T>(bool shown, params T[] items) => shown ? items : [];

    /// <summary>Names the source when the shown analysis tells less than its provider does elsewhere; null where the
    /// analysis is never narrower than the provider.</summary>
    protected virtual string? NarrowerSourceName => null;

    /// <summary>Whether the note says apart, in a sentence of its own, what the provider never tells: a scope of many
    /// chats would otherwise put it under the chats that tell less.</summary>
    protected virtual bool SaysApartWhatTheProviderNeverTells => false;

    /// <summary>The note a tab shows at its top about what it left out, in the words of the session's provider, or of
    /// the shown chats' own source where they tell less than the provider does elsewhere.</summary>
    /// <param name="data">Every kind the tab builds on; those the shown analysis knows drop out of the sentence.</param>
    protected string? MissingNote(SourceData data)
    {
        var missing = data.Kinds().Where(kind => !Tells(kind)).Aggregate(SourceData.None, (all, kind) => all | kind);
        if (missing == SourceData.None)
            return null;

        var narrowed = missing & AppState.Services.KnownData;
        var profile = AppState.Services.DataProvider?.Profile;
        if (narrowed == SourceData.None || NarrowerSourceName is not { } narrowerSource)
            return MissingDataNotes.For(missing.ToProviderData(), profile);

        return SaysApartWhatTheProviderNeverTells
            ? MissingDataNotes.For((missing & ~narrowed).ToProviderData(), narrowed.ToProviderData(), profile, narrowerSource)
            : MissingDataNotes.For(missing.ToProviderData(), profile, narrowerSource);
    }

    /// <summary>Null outside a statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabFlips)]
    public StatTabFlips? PageTabFlips { get; set; }

    private StatTabFlips? _subscribedTabFlips;

    /// <summary>Null outside a conversation's statistics page: the tab then keeps its views itself.</summary>
    [CascadingParameter(Name = CascadeNames.CardViews)]
    public CardViews? PageCardViews { get; set; }

    private readonly CardViews _ownCardViews = new();

    private CardViews CardViews => PageCardViews ?? _ownCardViews;

    /// <param name="card">The view property, unless one property keeps several choices.</param>
    protected TView CardView<TView>(TView fallback, [CallerMemberName] string card = "") where TView : notnull =>
        CardViews.Get(CardViews.KeyOf(this, card), fallback);

    protected void KeepCardView<TView>(TView view, [CallerMemberName] string card = "") where TView : notnull =>
        CardViews.Set(CardViews.KeyOf(this, card), view);

    /// <summary>The panel a tab opens on a message; it closes on a new analysis and when the page shows another tab.</summary>
    protected ConversationPanel ContextPanel { get; } = new();

    /// <summary>A card's link that opens <see cref="ContextPanel"/> on <paramref name="target"/>; none without one.</summary>
    protected RenderFragment? ContextLink(ConversationTarget? target, string text = MessageContextLinkComponent.ShowInChatText) =>
        MessageContextLinkComponent.For(this, target, text, ContextPanel);

    /// <summary>What the panel's messages come from; null for a tab that opens no panel.</summary>
    protected virtual object? ShownAnalysis => null;

    private readonly ReferenceCached<object, MemoCache> _derivedValuesOf = new();
    private MemoCache _derivedValues = new();

    /// <summary>What the values of <see cref="GetOrCompute{TValue}"/> come from: the analysis and the page's choices that
    /// shape them, as a tuple. A change of any part drops them all.</summary>
    protected abstract object DerivedFrom { get; }

    /// <summary>Cleared when <see cref="DerivedFrom"/> changes: fold any other state the value depends on into
    /// <paramref name="key"/>. A null result is cached too.</summary>
    protected TValue GetOrCompute<TValue>(string key, Func<TValue> valueFactory) =>
        _derivedValues.GetOrCompute(key, valueFactory);

    /// <summary>For a tab whose derived values depend on more than <see cref="DerivedFrom"/>.</summary>
    protected void DropDerivedValues()
    {
        _derivedValues.Clear();
        OnDerivedValuesDropped();
    }

    /// <summary>A base drops here what it keeps beside the values of <see cref="GetOrCompute{TValue}"/>.</summary>
    protected virtual void OnDerivedValuesDropped()
    {
    }

    private void HandlePageTabFlipped(object? sender, EventArgs args)
    {
        if (ContextPanel.CloseIfOpen())
            _ = StateHasChangedSafeAsync();
        OnPageTabFlipped();
    }

    /// <summary>The page has just shown another of its tabs; this one may be the tab it left.</summary>
    protected virtual void OnPageTabFlipped()
    {
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var derivedValues = _derivedValuesOf.Get(DerivedFrom, _ => new MemoCache());
        if (!ReferenceEquals(derivedValues, _derivedValues))
        {
            _derivedValues = derivedValues;
            OnDerivedValuesDropped();
        }

        if (ShownAnalysis is { } analysis)
            ContextPanel.CloseOnScopeChange(analysis);

        if (ReferenceEquals(_subscribedTabFlips, PageTabFlips))
            return;

        _subscribedTabFlips?.Flipped -= HandlePageTabFlipped;
        _subscribedTabFlips = PageTabFlips;
        _subscribedTabFlips?.Flipped += HandlePageTabFlipped;
    }

    public override void Dispose()
    {
        _subscribedTabFlips?.Flipped -= HandlePageTabFlipped;
        base.Dispose();
    }
}

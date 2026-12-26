using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelHighlightsTabComponent : ChannelTabBase
{
    private ChannelHighlights Highlights => Statistics.Highlights;

    protected PostCardViewModel MostViewed => GetOrCompute(nameof(MostViewed), () =>
        PostCard(Highlights.MostViewedPost, "view", "Most viewed post"));
    protected PostCardViewModel MostForwarded => GetOrCompute(nameof(MostForwarded), () =>
        PostCard(Highlights.MostForwardedPost, "forward", "Most forwarded post"));
    protected PostCardViewModel MostReacted => GetOrCompute(nameof(MostReacted), () =>
        PostCard(Highlights.MostReactedPost, "reaction", "Most reacted post"));
    protected PostCardViewModel MostCommented => GetOrCompute(nameof(MostCommented), () =>
        PostCard(Highlights.MostCommentedPost, "comment", "Most commented post"));
    protected PostCardViewModel LongestPost => GetOrCompute(nameof(LongestPost), () =>
        PostCard(Highlights.LongestPost, "char", "Longest post", compactCount: false));

    protected const string BiggestDayTitle = "Biggest day";

    protected ConversationTarget? BiggestDayTarget => ContextReadingFrom(Highlights.BiggestDay?.FirstMessageId, BiggestDayTitle);
    protected RenderFragment? BiggestDayLink => ContextLink(BiggestDayTarget, "Read the day");

    protected string BiggestDayValue => Highlights.BiggestDay is { } day ? NumberFormat.Quantity(day.MessagesCount, "post") : Placeholder.Missing;
    protected string BiggestDayCaption => Highlights.BiggestDay is { } day ? DateFormat.Day(day.Date) : string.Empty;

    protected string BusiestHourValue => SharedHighlights.BusiestHour(Highlights.BusiestHour);
    protected string? BusiestHourCaption =>
        Highlights.BusiestHour is { } busiest ? NumberFormat.Quantity(busiest.MessagesCount, "post") : null;

    protected KpiText LongestStreak => SharedHighlights.DaysOf(Highlights.LongestStreak);

    protected KpiText LongestSilence => SharedHighlights.DaysOf(Highlights.LongestSilence);

    protected KpiText? TopWord => SharedHighlights.TopWord(Highlights.TopWords.WhereShown(ShowCommonWords, CommonWords));

    protected KpiText? TopEmoji => SharedHighlights.TopEmoji(Highlights.TopEmoji);

    protected KpiText? TopHashtag => Highlights.TopHashtag is { } hashtag
        ? new($"#{hashtag.Hashtag}", $"used {NumberFormat.Quantity(hashtag.Count, "time")}")
        : null;

    private PostCardViewModel PostCard(PostHighlight? post, string singularUnit, string title, bool compactCount = true)
    {
        if (post is null)
            return new PostCardViewModel(title, Placeholder.Missing, string.Empty, string.Empty, Target: null);

        string count = compactCount ? NumberFormat.Compact(post.Value) : NumberFormat.Integer(post.Value);
        return new PostCardViewModel(
            title,
            $"{count} {NumberFormat.Noun(post.Value, singularUnit)}",
            post.TextPreview,
            DayLabel(post.Date),
            ContextAt(post.PostId, title));
    }

    protected RenderFragment? LinkOf(PostCardViewModel card) => ContextLink(card.Target, MessageContextLinkComponent.ShowInChannelText);

    protected sealed record PostCardViewModel(string Title, string Value, string Preview, string Caption, ConversationTarget? Target);
}

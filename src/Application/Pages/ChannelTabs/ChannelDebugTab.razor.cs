using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelDebugTabComponent : ChannelTabBase
{
    protected IReadOnlyList<Message> Posts => GetOrCompute(nameof(Posts), () => (IReadOnlyList<Message>)Statistics.Posts
        .OrderByDescending(message => message.Date)
        .ThenBy(message => message.MessageId, StringComparer.Ordinal)
        .ToList());

    // By message, as the table lists them and the tile beside counts them: an album is as many as its photos.
    protected int PostsWithViews => Statistics.Posts.Count(post => post.Views is not null);
    protected string TotalPostsValue => NumberFormat.Integer(Statistics.Posts.Count);

    protected static string Counter(int? value) => value.HasValue ? NumberFormat.Integer(value.Value) : Placeholder.Missing;
}

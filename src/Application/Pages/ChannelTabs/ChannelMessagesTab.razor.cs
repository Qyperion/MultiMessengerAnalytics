using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelMessagesTabComponent : ChannelTabBase
{
    // One author's posts are told apart from the unsigned ones by their column alone.
    private const int MinAuthorsToChooseFrom = 2;

    protected MessageSearchState Search { get; }

    /// <summary>Those who signed posts, named and ranked as on the Authors tab.</summary>
    protected IReadOnlyList<SearchAuthor> SearchAuthors => GetOrCompute<IReadOnlyList<SearchAuthor>>(nameof(SearchAuthors), () =>
    {
        List<SearchAuthor> authors = [.. Statistics.Authors.SigningAuthors.Select(author => new SearchAuthor(author.Attribution.Id, author.DisplayName))];
        return authors.Count >= MinAuthorsToChooseFrom ? authors : [];
    });

    public ChannelMessagesTabComponent() =>
        Search = new MessageSearchState(StatisticsDisplayConstants.Messages.PageSize, ContextTitle);

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        Search.ResetFor(Statistics);
    }

    protected override void OnPageTabFlipped()
    {
        if (Search.ContextPanel.CloseIfOpen())
            _ = StateHasChangedSafeAsync();
    }

    protected static MessageViewModel ToView(MessageWithHighlightings hit) =>
        new(hit.Message, SignatureOf(hit.Message), hit.TextSegments);

    private string ContextTitle(MessageViewModel message) =>
        $"{Statistics.TargetChannelName} · {ConversationLabels.Moment(message.Date)}";

    private static string? SignatureOf(Message post) => string.IsNullOrEmpty(post.PostAuthor) ? null : post.PostAuthor;
}

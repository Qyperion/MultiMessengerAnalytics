using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Globalization;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Asks the provider for the people of the group its roster lacks — who left, or whom a roster of some leaves out —
/// each by a message that shows them. Not cached, like the roster; an author it does not name stays "Deleted Account".</summary>
public class PeopleOutsideRosterStep : ProviderStep
{
    public ConversationDescriptor Conversation { get; set; } = default!;

    /// <summary>With the roster at first, then with whom the provider named too.</summary>
    public GroupPeople People { get; set; } = GroupPeople.None;

    /// <summary>Also those who wrote nothing, and only the group's service lines name them: a page writes those lines out, a
    /// summary keeps none of them.</summary>
    public bool AsksForPeopleOfEvents { get; set; }

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        if (Conversation.Kind != ConversationKind.Group || !AppState.Services.Has(ProviderCapabilities.AuthorLookup))
            return ExecutionResult.Next();

        var known = People.Roster.Users
            .Select(user => user.Id.Id)
            .Append(AppState.User.Id.Id)
            .ToHashSet(StringComparer.Ordinal);

        var named = new List<DtoUser>();
        var calls = new OptionalCallRound(endsWhenTriesRunOut: true);
        foreach (var batch in MessageOfEach(known).Chunk(ProviderLimits.MessageAuthorsBatchSize))
            named.AddRange(await AskAsync(provider, batch, calls, context.CancellationToken).ConfigureAwait(false));

        People = People with { OutsideRoster = named };
        return ExecutionResult.Next();
    }

    /// <summary>The newest message each wrote; of one who wrote none, the newest service line that names them.</summary>
    private IReadOnlyList<DtoMessageAuthor> MessageOfEach(HashSet<string> known)
    {
        var best = new Dictionary<string, (bool IsWritten, long Id, string MessageId)>(StringComparer.Ordinal);
        foreach (var message in (AppState.Residency.GetMessageChunks(Conversation.ResidencyKey) ?? []).SelectMany(chunk => chunk))
        {
            if (!long.TryParse(message.MessageId, CultureInfo.InvariantCulture, out var id))
                continue;

            Offer(message.FromId, isWritten: true);
            if (!AsksForPeopleOfEvents)
                continue;

            foreach (var personId in PeopleOfEvent(message))
                Offer(personId, isWritten: false);

            void Offer(string? personId, bool isWritten)
            {
                if (string.IsNullOrEmpty(personId) || known.Contains(personId))
                    return;

                if (!best.TryGetValue(personId, out var kept) || (isWritten, id).CompareTo((kept.IsWritten, kept.Id)) > 0)
                    best[personId] = (isWritten, id, message.MessageId);
            }
        }

        return [.. best.Select(pair => new DtoMessageAuthor(pair.Key, pair.Value.MessageId))];
    }

    private static IEnumerable<string?> PeopleOfEvent(DtoMessage message) =>
        [message.ServiceEvent?.ActorUserId, message.ServiceAction?.ActorUserId, .. message.ServiceAction?.AffectedUserIds ?? []];

    // A message the server no longer finds fails its whole batch, so a failed batch is asked again one by one.
    private async Task<IReadOnlyList<DtoUser>> AskAsync(
        IDataProvider provider, IReadOnlyList<DtoMessageAuthor> authors, OptionalCallRound calls, CancellationToken cancellationToken)
    {
        var named = await WorkflowRetryHelper.OptionalAsync(
            token => provider.GetMessageAuthors(Conversation.InputPeer, authors, token),
            $"{nameof(PeopleOutsideRosterStep)}:{Conversation.Id}",
            authors.Count > 1 ? $"asking for its {authors.Count} people one by one" : $"{authors[0].UserId} stays without a name",
            cancellationToken,
            round: calls).ConfigureAwait(false);
        if (named is not null || authors.Count == 1 || calls.HasEnded)
            return named ?? [];

        var oneByOne = new List<DtoUser>();
        foreach (var author in authors)
            oneByOne.AddRange(await AskAsync(provider, [author], calls, cancellationToken).ConfigureAwait(false));
        return oneByOne;
    }
}

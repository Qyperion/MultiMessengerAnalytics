using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Roster names are claimed after the authors', so a silent "m" next to an author "m" reads "m 2", and an
/// author the analysis already numbered keeps that number.</summary>
public static class RosterNames
{
    /// <returns>Id → name; a name-less roster member's name is its id, as for a name-less author.</returns>
    public static IReadOnlyDictionary<string, string> Build(IEnumerable<User> authors, IEnumerable<DtoUser> roster)
    {
        var authorList = authors.Where(author => !string.IsNullOrEmpty(author.Id)).ToList();
        var rosterList = roster.ToList();
        var authorIds = authorList.Select(author => author.Id).ToHashSet(StringComparer.Ordinal);

        // A name-less member is shown "No name · {id}", so that name is theirs before anyone else can take it.
        var names = new UniqueDisplayNames();
        foreach (var author in authorList)
            if (author.FullName == author.Id)
                names.Claim(User.NamelessDisplayName(author.Id));
        foreach (var member in rosterList)
            if (member.Id?.Id is { Length: > 0 } id && string.IsNullOrWhiteSpace(member.FullName) && !authorIds.Contains(id))
                names.Claim(User.NamelessDisplayName(id));

        var nameById = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var author in authorList)
            nameById[author.Id] = names.Claim(author.FullName);

        foreach (var member in rosterList)
        {
            if (member.Id?.Id is not { Length: > 0 } id)
                continue;

            var isAuthor = nameById.TryGetValue(id, out var authorName);
            if (string.IsNullOrWhiteSpace(member.FullName))
            {
                if (!isAuthor)
                    nameById[id] = names.Claim(id);
                continue;
            }

            if (authorName is not null && (authorName == member.FullName || UniqueDisplayNames.IsNumbered(authorName, member.FullName)))
                continue;

            nameById[id] = names.Claim(member.FullName);
        }

        return nameById;
    }

    public static IReadOnlyList<DtoUser> Silent(IEnumerable<User> authors, IEnumerable<DtoUser> roster)
    {
        var authorIds = authors
            .Select(author => author.Id)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet(StringComparer.Ordinal);

        return [.. roster.Where(member => member.Id?.Id is { Length: > 0 } id && !authorIds.Contains(id))];
    }
}

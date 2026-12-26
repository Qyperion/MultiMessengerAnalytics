using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public sealed record ReactedMessage(Message Message, int Reactions);

/// <summary>The photos, videos, GIFs, voice and video messages with the most reactions, of every type in one list.
/// Only media with at least <see cref="StatisticsConstants.Reactions.MinReactionsForMostReactedMedia"/> reactions take
/// part: in a pair nearly every reacted file has one, and a list of them would be the earliest ones, not the best.</summary>
public sealed class MostReactedMediaStatistics
{
    public static IReadOnlyList<MediaType> Types { get; } =
        [MediaType.Photo, MediaType.Video, MediaType.Gif, MediaType.VoiceMsg, MediaType.VideoMsg];

    /// <summary>Best first, by <see cref="TopMessage"/>'s rule.</summary>
    public IReadOnlyList<ReactedMessage> Top { get; }

    /// <summary>The media of <see cref="Types"/> the source can hold that have a reaction.</summary>
    public int Reacted { get; }

    /// <summary>Of <see cref="Reacted"/>, those with enough reactions to take part.</summary>
    public int Eligible { get; }

    public MostReactedMediaStatistics(IEnumerable<Message> messages, MediaTypeSet mediaTypes)
    {
        var shown = Types.Where(mediaTypes.Contains).ToHashSet();
        var reacted = messages
            .Where(message => shown.Contains(message.Media.Type) && message.ReactionsCount > 0)
            .Select(message => (message, message.ReactionsCount))
            .ToList();
        var eligible = reacted
            .Where(candidate => candidate.ReactionsCount >= StatisticsConstants.Reactions.MinReactionsForMostReactedMedia)
            .ToList();

        Reacted = reacted.Count;
        Eligible = eligible.Count;
        Top = [.. TopMessage.Top(eligible, StatisticsConstants.Reactions.MostReactedMediaCount)
            .Select(entry => new ReactedMessage(entry.Message, entry.Value))];
    }
}

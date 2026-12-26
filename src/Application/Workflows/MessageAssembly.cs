using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Shared by the dialog load and the Global run, so their corpora match by construction. Dedupes because the
/// cached base and a delta can overlap at the boundary. Ordered by the shown time, so a gap between neighbours is never
/// negative; where the zone changes, messages of the hours the two clocks share come interleaved.</summary>
public static class MessageAssembly
{
    public static Message[] Assemble(IEnumerable<MessageChunk> chunks, ZoneTimeline zones)
        => (chunks ?? [])
            .SelectMany(x => x)
            .DistinctBy(x => x.MessageId)
            .Select(x => x.ToDomain(zones))
            .InSentOrder()
            .ToArray();
}

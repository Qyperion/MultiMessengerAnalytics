using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class MediaCountsExtensions
{
    extension(MediaCounts)
    {
        public static MediaCounts Of(params (MediaType Type, int Count)[] countsByType) =>
            MediaCounts.Of(countsByType.ToDictionary(entry => entry.Type, entry => entry.Count));
    }
}

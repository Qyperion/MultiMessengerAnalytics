using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class MediaSearchFormComponent : MediaTypesSearchFormComponent<MediaSearchOptions>
{
    /// <summary>False where files come without a size, so no size could match.</summary>
    protected bool TellsMediaDetails => KnownData.HasFlag(SourceData.MediaDetails);
}

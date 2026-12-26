using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

public interface IGlobalChatSelectionStore
{
    Task<IReadOnlyList<GlobalSelectionOverride>> Get(CancellationToken cancellationToken = default);

    Task Save(IReadOnlyList<GlobalSelectionOverride> overrides, CancellationToken cancellationToken = default);
}

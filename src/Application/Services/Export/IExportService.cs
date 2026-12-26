using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Services.Export;

public interface IExportService
{
    /// <param name="zones">What the dates of <paramref name="messages"/> are written in.</param>
    Task WriteMessagesJsonAsync(
        Stream destination,
        string dialogId,
        string dialogName,
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        ZoneTimeline zones,
        CancellationToken cancellationToken = default);
}

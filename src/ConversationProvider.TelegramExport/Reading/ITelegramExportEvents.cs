using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;

/// <param name="IsLeft">From the section of chats the account has left.</param>
public sealed record TelegramExportChatHeader(string? Name, string? Type, long? Id, bool IsLeft);

/// <summary>A <see cref="JsonElement"/> is valid only during the call that hands it over.</summary>
public interface ITelegramExportEvents
{
    ValueTask OwnerAsync(JsonElement personalInformation, CancellationToken cancellationToken);

    /// <returns><see langword="false"/> to pass over the chat: its messages are then never read into memory.</returns>
    ValueTask<bool> BeginChatAsync(TelegramExportChatHeader header, CancellationToken cancellationToken);

    ValueTask MessageAsync(JsonElement message, CancellationToken cancellationToken);

    /// <summary>Only for a chat <see cref="BeginChatAsync"/> accepted.</summary>
    ValueTask EndChatAsync(CancellationToken cancellationToken);
}

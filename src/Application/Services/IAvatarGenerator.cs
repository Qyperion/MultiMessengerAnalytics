using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Services;

public interface IAvatarGenerator
{
    string GenerateAvatar(DtoUser user);
}

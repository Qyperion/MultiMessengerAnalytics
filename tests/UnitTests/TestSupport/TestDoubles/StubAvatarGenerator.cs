using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class StubAvatarGenerator : IAvatarGenerator
{
    public string Avatar { get; init; } = "avatar";
    public bool Called { get; private set; }

    public string GenerateAvatar(DtoUser user)
    {
        Called = true;
        return Avatar;
    }
}

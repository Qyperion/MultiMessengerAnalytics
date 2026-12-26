using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class PeerNameResolverTests
{
    private static readonly PeerNameResolver Resolver = new(
        new Dictionary<long, User>
        {
            [5] = new() { id = 5, first_name = "Olive", last_name = "Reed" },
            [6] = new() { id = 6, first_name = "Weather", username = "weather_bot" },
        },
        new Dictionary<long, ChatBase>
        {
            [10] = new Chat { id = 10, title = "Hikers" },
            [800] = new Channel { id = 800, title = "Trail news" },
        });

    public static TheoryData<Peer, string> Peers => new()
    {
        { new PeerUser { user_id = 5 }, "Olive Reed" },
        { new PeerChat { chat_id = 10 }, "Hikers" },
        { new PeerChannel { channel_id = 800 }, "Trail news" },
        { new PeerUser { user_id = 99 }, string.Empty },
        { new PeerChannel { channel_id = 99 }, string.Empty },
    };

    [Theory]
    [MemberData(nameof(Peers), DisableDiscoveryEnumeration = true)]
    public void Resolve_NamesWhoeverTheAnswerCameWith(Peer peer, string expected) => Resolver.Resolve(peer).Should().Be(expected);

    [Theory]
    [InlineData(6, "@weather_bot")]
    [InlineData(5, "Olive Reed")]
    [InlineData(99, "")]
    public void ResolveBot_PrefersTheUsername(long botId, string expected) => Resolver.ResolveBot(botId).Should().Be(expected);
}

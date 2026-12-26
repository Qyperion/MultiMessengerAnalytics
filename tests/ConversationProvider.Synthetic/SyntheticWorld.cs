using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

/// <summary>What every account of the made-up messenger holds: the generated world of the standard seed, and the chat in
/// which the messenger itself writes to the account.</summary>
public static class SyntheticWorld
{
    /// <summary>The messenger's own account, which writes the notices.</summary>
    public static Person Service { get; } = new(777, SyntheticConversationProviderInfo.MessengerDisplayName, string.Empty);

    /// <summary>A new private chat each step of <see cref="Grown"/> brings starts with this one's id plus the step.</summary>
    public const long FirstNewcomerId = 5000;

    private static readonly Lazy<World> Standard = new(() => WithServiceChat(WorldGenerator.Create(WorldGenerator.StandardSeed)));

    public static World Base => Standard.Value;

    /// <summary>The chats that get new messages at each step.</summary>
    public static IReadOnlyList<string> GrowingChats { get; } =
        [WorldGenerator.DailyPartner.FullName, WorldGenerator.SmallGroupName, WorldGenerator.UnsignedChannelName];

    /// <summary>The world <paramref name="steps"/> steps on: at each, two new messages in the daily partner's chat and in
    /// the small group, a new post in the channel that does not sign its posts, and one new private chat. The same steps
    /// give the same world.</summary>
    public static World Grown(World world, int steps)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfNegative(steps);

        var chats = world.Chats.ToList();
        for (var step = 1; step <= steps; step++)
        {
            var at = WorldGenerator.EndUtc.AddHours(step);
            for (var index = 0; index < chats.Count; index++)
            {
                if (GrowingChats.Contains(chats[index].Name, StringComparer.Ordinal))
                    chats[index] = chats[index] with { History = [.. chats[index].History, .. NewLines(chats[index], world.Owner, step, at)] };
            }

            chats.Add(Newcomer(world.Owner, step, at));
        }

        return world with { Chats = chats };
    }

    public static Person NewcomerOf(int step) => new(FirstNewcomerId + step, "New", $"Contact {step}");

    private static IEnumerable<Entry> NewLines(Chat chat, Person owner, int step, DateTime at)
    {
        if (chat.Kind == ChatKind.Channel)
        {
            var author = chat.Members.First(member => member.Id != owner.Id);
            yield return new Message(author, at, $"News of the hour, number {step}.") { Counters = new PostCounters(Views: 120, Forwards: 1, Comments: 0) };
            yield break;
        }

        var other = chat.Members.First(member => member.Id != owner.Id);
        yield return new Message(other, at, $"Something new, number {step}.");
        yield return new Message(owner, at.AddMinutes(3).AddSeconds(14), $"Got it, thanks for number {step}.");
    }

    private static Chat Newcomer(Person owner, int step, DateTime at)
    {
        var newcomer = NewcomerOf(step);
        return new Chat(newcomer.Id, ChatKind.Private, newcomer.FullName, [owner, newcomer],
        [
            new Message(newcomer, at.AddMinutes(10).AddSeconds(5), "Hi, I have just joined."),
            new Message(owner, at.AddMinutes(12).AddSeconds(41), "Welcome!"),
        ]);
    }

    private static World WithServiceChat(World world)
    {
        var first = WorldGenerator.StartUtc.AddDays(1);
        Entry[] notices =
        [
            new Message(Service, first.AddHours(2).AddSeconds(17), "Welcome to Lumen. Your account is ready."),
            new Message(Service, first.AddDays(400).AddSeconds(42), "A new device signed in to your account."),
            new Message(Service, first.AddDays(1100).AddSeconds(8), "Your account settings were changed."),
        ];
        return world with { Chats = [.. world.Chats, new Chat(Service.Id, ChatKind.Private, Service.FullName, [world.Owner, Service], notices)] };
    }
}

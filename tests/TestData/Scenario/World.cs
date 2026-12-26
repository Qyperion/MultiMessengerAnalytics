namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>Everything one account's export holds, in no format's terms.</summary>
public sealed record World(Person Owner, IReadOnlyList<Chat> Chats)
{
    /// <summary>Every person of the world, the owner first, each once.</summary>
    public IEnumerable<Person> People => Chats
        .SelectMany(chat => chat.Members.Concat(chat.History.SelectMany(PeopleOf)))
        .Prepend(Owner)
        .DistinctBy(person => person.Id);

    private static IEnumerable<Person> PeopleOf(Entry entry) => entry switch
    {
        GroupEvent change => change.Members.Prepend(change.Author),
        Message { ViaBot: { } bot } message => [message.Author, bot],
        _ => [entry.Author],
    };
}

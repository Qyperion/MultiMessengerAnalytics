using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Live;

/// <summary>The people of a world as one account sees them: the world's owner is the account's owner.</summary>
public sealed class LivePeople(long worldOwnerId, Person owner)
{
    public Person Owner => owner;

    public Person Of(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        return person.Id == worldOwnerId ? owner : person;
    }

    public static string IdOf(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);

        return LiveAccount.Text(person.Id);
    }

    public string UserIdOf(Person person) => IdOf(Of(person));

    /// <summary>Who a chat with one person is with: the owner for the chat with themself.</summary>
    public Person PartnerOf(Chat chat)
    {
        ArgumentNullException.ThrowIfNull(chat);

        return chat.Kind == ChatKind.Self ? owner : chat.Members.Single(member => member.Id != worldOwnerId);
    }

    /// <summary>A new object every time: the app sets a photo on the user it is given.</summary>
    public DtoUser UserOf(Person person)
    {
        var seen = Of(person);
        return new DtoUser
        {
            Id = IdOf(seen),
            IsBot = seen.IsBot,
            FirstName = seen.FirstName,
            LastName = seen.LastName,
            UserName = seen.Username ?? string.Empty,
            Phone = seen.Phone ?? string.Empty,
            AccessHash = LiveAccount.Text(seen.Id * AccessHashFactor),
        };
    }

    private const long AccessHashFactor = 7919;
}

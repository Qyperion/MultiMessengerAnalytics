using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;

namespace MultiMessengerAnalytics.Domain.MessagesSearching;

public static class MessagesSeekerProvider
{
    public static IMessagesSeeker GetMessagesSeeker(MessagesSearchOptions searchOptions)
    {
        return searchOptions switch
        {
            TextMessagesSearchOptions textSearchOptions => new TextMessagesSeeker(textSearchOptions),
            CallMessagesSearchOptions callSearchOptions => new CallMessagesSeeker(callSearchOptions),
            MediaMessagesSearchOptions mediaSearchOptions => new MediaMessagesSeeker(mediaSearchOptions),
            _ => throw new NotSupportedException("Not supported search options")
        };
    }
}

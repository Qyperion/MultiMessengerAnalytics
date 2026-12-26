using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Hosting.Exceptions;
using MultiMessengerAnalytics.Hosting.Settings;

using System.Reflection;

namespace MultiMessengerAnalytics.Hosting;

public static class ConversationProviderLoader
{
    public static IReadOnlyCollection<IConversationProvider> LoadConversationProviders(ConversationProvidersSettings conversationProviderSettings)
    {
        var conversationProviderAssemblies = conversationProviderSettings.EnabledConversationProviders
            .Select(LoadProviderAssembly)
            .ToArray();

        return ReflectionHelper.ActivateAll<IConversationProvider>(conversationProviderAssemblies);
    }

    // A provider must be referenced by the host: Assembly.Load resolves only names in its dependency list.
    private static Assembly LoadProviderAssembly(string conversationProviderName)
    {
        try
        {
            return Assembly.Load(conversationProviderName);
        }
        catch (FileNotFoundException)
        {
            throw new ConversationProviderNotFoundException(conversationProviderName);
        }
    }
}

using Microsoft.Extensions.DependencyInjection;

namespace MultiMessengerAnalytics.ConversationProvider;

public interface IConversationProvider
{
    void ConfigureServices(IServiceCollection services);
    IConversationProviderInfo GetConversationProviderInfo();
}

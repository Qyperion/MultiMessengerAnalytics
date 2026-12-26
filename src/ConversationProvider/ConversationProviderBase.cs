using Microsoft.Extensions.DependencyInjection;

namespace MultiMessengerAnalytics.ConversationProvider;

public abstract class ConversationProviderBase<TInfo, TFactory> : IConversationProvider
    where TInfo : IConversationProviderInfo, new()
    where TFactory : class, IDataProviderFactory
{
    public void ConfigureServices(IServiceCollection services)
    {
        ConfigureProviderServices(services);
        services.AddSingleton<IDataProviderFactory, TFactory>();
    }

    public IConversationProviderInfo GetConversationProviderInfo() => new TInfo();

    protected virtual void ConfigureProviderServices(IServiceCollection services)
    {
    }
}

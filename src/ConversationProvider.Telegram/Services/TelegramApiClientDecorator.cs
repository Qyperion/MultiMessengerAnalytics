namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

/// <summary>Decorators list <see cref="ITelegramApiClient"/> themselves, so none can miss a call.</summary>
public abstract class TelegramApiClientDecorator(ITelegramApiClient inner) : IDisposable
{
    private bool _isDisposed;

    protected ITelegramApiClient Inner { get; } = inner ?? throw new ArgumentNullException(nameof(inner));

    public bool IsAuthorized => Inner.IsAuthorized;

    public void Dispose()
    {
        if (_isDisposed)
            return;

        if (Inner is IDisposable disposable)
            disposable.Dispose();

        _isDisposed = true;
    }
}

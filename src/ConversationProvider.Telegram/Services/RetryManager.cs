namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

public class RetryManager(TimeSpan waitTime, int retryCount, Func<Exception, bool> shouldRetry)
{
    public async Task<T> ExecuteWithRetries<T>(Func<Task<T>> taskFactory, CancellationToken cancellationToken = default)
    {
        var counter = retryCount;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await taskFactory().ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException && shouldRetry(exception))
            {
                if (counter-- == 0)
                    throw;

                await Task.Delay(waitTime, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}

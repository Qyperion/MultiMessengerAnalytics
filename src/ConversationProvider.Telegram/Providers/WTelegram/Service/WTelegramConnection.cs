using Serilog;

using System.Net;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <summary>Opens a lost connection again before the next call. Left to itself WTelegramClient (≤ 4.4.x) tries once, five
/// seconds later; when that fails, every later call waits forever and sends nothing. Disposing only detaches from the
/// client; the client belongs to the caller.</summary>
internal sealed class WTelegramConnection : IDisposable
{
    // The client counts its tries modulo this number and gives up at zero: 1 leaves every try to this class, 0 divides by zero.
    private const int NoReconnectsOfItsOwn = 1;

    private const DcOption.Flags NotForAccounts = DcOption.Flags.cdn | DcOption.Flags.tcpo_only | DcOption.Flags.media_only;

    private readonly Client _client;
    private readonly Lock _lock = new();
    private ReactorError? _loss;
    private Task _reopening = Task.CompletedTask;
    private bool _isDisposed;

    public WTelegramConnection(Client client)
    {
        _client = client;
        _client.MaxAutoReconnects = NoReconnectsOfItsOwn;
        _client.OnOther += OnLoss;
    }

    // Raised once the client has put the dead connection away, so a new one can take its place at once.
    private Task OnLoss(IObject notice)
    {
        if (notice is ReactorError loss)
        {
            Log.Warning("The connection to Telegram was lost ({Reason}); the next call opens it again", loss.Exception.Message);
            lock (_lock)
                _loss = loss;
        }

        return Task.CompletedTask;
    }

    /// <summary>Calls made meanwhile wait for the same try; one its caller gives up leaves the try to the others.</summary>
    public Task ReopenIfLostAsync(CancellationToken token)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_reopening.IsCompleted)
            {
                if (_loss is not { } loss)
                    return Task.CompletedTask;

                _reopening = Task.Run(() => ReopenAsync(loss), CancellationToken.None);
            }

            return _reopening.WaitAsync(token);
        }
    }

    private async Task ReopenAsync(ReactorError loss)
    {
        WTelegramClientConfig.ServerAddress.Value = OwnAddress(_client.TLConfig);
        try
        {
            await _client.ConnectAsync().ConfigureAwait(false);
        }
        catch
        {
            // The client would answer every later try with this one's failure, and hold up what is sent until then.
            await _client.ResetAsync(resetUser: false, resetSessions: false).ConfigureAwait(false);
            throw;
        }

        lock (_lock)
        {
            if (ReferenceEquals(_loss, loss))
                _loss = null;
        }

        Log.Information("The connection to Telegram is open again");
    }

    // When no address of the account's data center answers, the client goes on to the default server, of data center 2, and
    // stays there, where an account of another one is not signed in. Told the account's own address, it has nowhere to go on to.
    private static string? OwnAddress(Config? config) =>
        config?.dc_options.FirstOrDefault(option => option.id == config.this_dc && (option.flags & NotForAccounts) == default) is { } own
            ? $"{own.id}>{new IPEndPoint(IPAddress.Parse(own.ip_address), own.port)}"
            : null;

    public void Dispose()
    {
        lock (_lock)
            _isDisposed = true;

        _client.OnOther -= OnLoss;
    }
}

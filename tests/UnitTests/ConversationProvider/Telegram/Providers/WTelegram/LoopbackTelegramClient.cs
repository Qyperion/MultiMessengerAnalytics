using System.Net;
using System.Net.Sockets;

using TL;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram;

/// <summary>A client over a real connection to a listener on this computer that stands for Telegram's server and never
/// answers: a request the test does not answer stays underway until the connection drops.</summary>
internal sealed class LoopbackTelegramClient : OfflineTelegramClient
{
    private readonly int _dataCenter;
    private readonly TcpListener _server = new(IPAddress.Loopback, 0);
    private readonly List<TcpClient> _serverSides = [];

    /// <param name="dataCenter">Where the account is kept.</param>
    /// <param name="answer">Asked only while the connection is open.</param>
    public LoopbackTelegramClient(int dataCenter, Func<object, object?> answer)
        : base(answer)
    {
        _dataCenter = dataCenter;
        _server.Start();
        PretendKeyAgreed();
        TcpHandler = ConnectAsync;
    }

    public bool IsNetworkUp { get; set; } = true;

    /// <summary>What connecting waits for, once the network is up.</summary>
    public Task Handshake { get; set; } = Task.CompletedTask;

    /// <summary>The addresses connected to or tried, in order.</summary>
    public List<string> Addresses { get; } = [];

    public string OwnAddress => ServerEndpoint.ToString();

    private IPEndPoint ServerEndpoint => (IPEndPoint)_server.LocalEndpoint;

    /// <summary>Completes when the client has noticed, and whoever listens to it has been told.</summary>
    public Task DropConnectionAsync()
    {
        var loss = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Added only now: handlers are called in the order they were added, and a test that went on before the others were
        // told would send its next call over the dead connection.
        OnOther += notice =>
        {
            if (notice is ReactorError)
                loss.TrySetResult();
            return Task.CompletedTask;
        };

        lock (_serverSides)
            _serverSides.ForEach(connection => connection.Dispose());
        return loss.Task;
    }

    private async Task<TcpClient> ConnectAsync(string host, int port)
    {
        lock (Addresses)
            Addresses.Add($"{host}:{port}");

        await Handshake;
        if (!IsNetworkUp)
            throw new SocketException((int)SocketError.NetworkUnreachable);

        var accepting = _server.AcceptTcpClientAsync();
        var connection = new TcpClient();
        await connection.ConnectAsync(ServerEndpoint);
        var serverSide = await accepting;
        lock (_serverSides)
            _serverSides.Add(serverSide);
        return connection;
    }

    protected override object? Answer(object query) => query switch
    {
        IMethod<Config> => new Config
        {
            this_dc = _dataCenter,
            dc_options = [new DcOption { id = _dataCenter, ip_address = ServerEndpoint.Address.ToString(), port = ServerEndpoint.Port }],
        },
        IMethod<Pong> => new Pong(),
        IMethod<Updates_State> => new Updates_State(),
        _ => Disconnected ? null : base.Answer(query),
    };

    public void CloseServer()
    {
        lock (_serverSides)
            _serverSides.ForEach(connection => connection.Dispose());
        _server.Dispose();
    }
}

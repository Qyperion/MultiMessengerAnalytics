using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;

using System.Reflection;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram;

/// <summary>WTelegramClient's own client with its one door to the server replaced: the test answers every request, and none
/// leaves this computer.</summary>
internal class OfflineTelegramClient : Client
{
    private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly Func<object, object?> _answer;

    /// <param name="answer">The answer to a request, or the exception it ends in; null sends the request for real.</param>
    public OfflineTelegramClient(Func<object, object?> answer)
        : base(WTelegramClientConfig.Create(new ApiCredentials(1, "00000000000000000000000000000000")), new MemoryStream())
    {
        _answer = answer;
        TcpHandler = (host, _) => throw new InvalidOperationException($"A test connects to no server, {host} included");
    }

    /// <summary>The names of the requests, in order.</summary>
    public List<string> Asked { get; } = [];

    public override Task<T> Invoke<T>(IMethod<T> query)
    {
        lock (Asked)
            Asked.Add(query.GetType().Name);

        return Answer(query) switch
        {
            null => base.Invoke(query),
            Exception failure => Task.FromException<T>(failure),
            T result => Task.FromResult(result),
            var other => throw new InvalidOperationException($"{query.GetType().Name} answers with no {other.GetType().Name}"),
        };
    }

    protected virtual object? Answer(object query) => _answer(query);

    /// <summary>As after a connection was made: the client then asks for none.</summary>
    public void PretendConnected() => SetField(this, "_connecting", Task.CompletedTask);

    /// <summary>As with the session an earlier sign-in stored.</summary>
    public void PretendSignedInAs(long userId) => SetField(FieldOf(this, "_session"), "UserId", userId);

    /// <summary>As with a key agreed on earlier, so connecting negotiates none.</summary>
    protected void PretendKeyAgreed()
    {
        const int keyLength = 256;
        var dataCenter = FieldOf(this, "_dcSession");
        SetField(dataCenter, "AuthKey", new byte[keyLength]);
        SetField(dataCenter, "authKeyID", 1L);
    }

    private static FieldInfo Field(object owner, string name) =>
        (owner is Client ? typeof(Client) : owner.GetType()).GetField(name, AnyMember)
        ?? throw new InvalidOperationException($"WTelegramClient has no field {name} any more");

    private static object FieldOf(object owner, string name) =>
        Field(owner, name).GetValue(owner) ?? throw new InvalidOperationException($"{name} is empty");

    private static void SetField(object owner, string name, object value) => Field(owner, name).SetValue(owner, value);
}

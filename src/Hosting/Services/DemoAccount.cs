using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.Hosting.Services;

/// <summary>The one account of the data folder, whose token signs every visitor of the demo in. The host opens it before
/// its first request and does not start without it: an account that would not open sends its visitor to sign out, and the
/// demo, which has no such page, would send them back to Home without end.</summary>
public sealed class DemoAccount(IServiceScopeFactory scopeFactory, IStorageSettings storage) : IAuthTokenStore, IHostedLifecycleService
{
    private string? _token;

    public Task<string?> GetToken() => Task.FromResult(_token);

    public Task StoreToken(string jwt) => Task.CompletedTask;

    public Task ClearToken() => Task.CompletedTask;

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        // The provider outlives the scope: the process keeps it for every visitor.
        var scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
            (_token, _) = await SignInAsync(scope.ServiceProvider, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Signs the account in as a visitor is, for work with no page.</summary>
    /// <param name="circuit">A scope of its own, as a browser tab has.</param>
    public async Task<ScopedAppState> OpenCircuitAsync(IServiceProvider circuit, CancellationToken cancellationToken)
    {
        var (_, provider) = await SignInAsync(circuit, cancellationToken).ConfigureAwait(false);
        return DemoCircuit.Open(circuit, provider);
    }

    private async Task<(string Token, IDataProvider Provider)> SignInAsync(IServiceProvider circuit, CancellationToken cancellationToken)
    {
        var sessions = circuit.GetRequiredService<ISessionManager>();
        var session = TheOnlyOne(sessions.ListResumableSessions());
        try
        {
            // The zone is a fallback: the prepared session has its own.
            var token = await sessions.ActivateSession(session.SessionId, TimeZoneInfo.Utc).ConfigureAwait(false);
            var provider = await circuit.GetRequiredService<IDataProviderLocator>()
                .Locate(session.SessionId, session.ProviderName, cancellationToken: cancellationToken).ConfigureAwait(false);
            return (token, provider);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw NotPrepared("holds an account that does not open", exception);
        }
    }

    private SessionInfo TheOnlyOne(IReadOnlyList<SessionInfo> sessions) => sessions switch
    {
        [] => throw NotPrepared("holds none"),
        [{ AwaitsFirstSetup: true }] => throw NotPrepared("holds one that has not finished its first setup"),
        [var session] => session,
        _ => throw NotPrepared($"holds {sessions.Count}"),
    };

    private InvalidOperationException NotPrepared(string found, Exception? cause = null) => new(
        $"""
        The demo shows the one signed-in account of its data folder, and {Path.GetFullPath(storage.RootDirectory)} {found}.
        Prepare an empty folder with
            dotnet run --project tests/DemoExport -- --data <folder>
        and start the host with Storage__RootDirectory set to it.
        """,
        cause);

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

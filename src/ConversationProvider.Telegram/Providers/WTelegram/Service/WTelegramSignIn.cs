using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <summary>Disposing only detaches from the client; the client belongs to the caller.</summary>
internal sealed class WTelegramSignIn : IDisposable
{
    private const int LoginRetryCount = 3;
    private static readonly TimeSpan LoginRetryDelay = TimeSpan.FromSeconds(1);

    // The client tells of an error before it has cleaned up after the login, and says nothing once it has. It takes no time of
    // its own, only its turn on a busy computer.
    private static readonly TimeSpan CleanUpAllowance = TimeSpan.FromMilliseconds(100);

    private readonly Client _client;
    private volatile CodeDelivery? _lastCodeDelivery;
    private volatile string? _passwordHint;

    // Set while the client waits for the next value of a login: to one that waits for none, a code would be a phone number.
    private volatile bool _isLoginUnderway;

    public WTelegramSignIn(Client client)
    {
        _client = client;
        _client.OnOther += OnSignInDetails;
    }

    // WTelegramClient passes these only to OnOther, raised before Login returns the next step. Its resend clock starts
    // just before, so the wait taken here never ends earlier than the one it enforces.
    private Task OnSignInDetails(IObject details)
    {
        switch (details)
        {
            case Auth_SentCode sentCode:
                _lastCodeDelivery = SentCodeMapping.ToDelivery(sentCode, DateTime.UtcNow);
                break;
            case Account_Password password:
                _passwordHint = password.hint;
                break;
        }

        return Task.CompletedTask;
    }

    // The first Login opens the MTProto connection and may hit a transient socket fault.
    private static Task<string> LoginWithTransientRetry(Func<Task<string>> login, CancellationToken cancellationToken)
    {
        var retryManager = new RetryManager(
            LoginRetryDelay,
            LoginRetryCount,
            shouldRetry: exception => exception is InvalidOperationException || ConnectivityFault.IsTransient(exception));

        return retryManager.ExecuteWithRetries(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await login().ConfigureAwait(false);
        }, cancellationToken);
    }

    // Login keeps an error for good and answers every later value with it, so the client is made to forget the login.
    private async Task<string> LoginAsync(string? value)
    {
        try
        {
            return await _client.Login(value).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _isLoginUnderway = false;

            // A login begun before the clean-up of this one ended would lose its phone number to it.
            await Task.Delay(CleanUpAllowance).ConfigureAwait(false);
            await _client.ResetAsync().ConfigureAwait(false);

            // The client cancels what it was sending over a connection it lost.
            if (exception is OperationCanceledException)
                throw new IOException(exception.Message, exception);

            throw;
        }
    }

#pragma warning disable MA0027 // The classifier creates a SignInRejectedException with the original RpcException as its cause.
    /// <summary>Gives the login its next value. An error here is the end of it, the tries used up or the connection broken
    /// halfway: only a new code helps.</summary>
    private async Task<string> ContinueLoginAsync(string? value)
    {
        if (!_isLoginUnderway)
            throw new SignInRejectedException(SignInRejection.CodeExpired);

        try
        {
            return await LoginAsync(value).ConfigureAwait(false);
        }
        catch (RpcException ex) when (SignInErrorClassifier.Classify(ex) is { } rejection)
        {
            throw rejection;
        }
        catch (Exception ex)
        {
            throw new SignInRejectedException(SignInRejection.CodeExpired, ex);
        }
    }

    public async Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken)
    {
        string result;
        try
        {
            result = await LoginWithTransientRetry(() => LoginAsync(mobilePhone), cancellationToken).ConfigureAwait(false);
        }
        catch (RpcException ex) when (SignInErrorClassifier.Classify(ex) is { } rejection)
        {
            throw rejection;
        }

        // Login answers with the next value it needs; "verification_code" means the code was sent.
        if (result != WTelegramLoginStep.VerificationCode)
            throw SignInErrorClassifier.UnsupportedStep(result);

        _isLoginUnderway = true;
        return _lastCodeDelivery;
    }

    // Login("") while a code is awaited is WTelegramClient's resend request; without a next type it would sign in with
    // the empty code instead and end the login.
    public async Task<CodeDelivery?> ResendCode(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_lastCodeDelivery?.ResendChannel is null)
            throw new InvalidOperationException("Telegram offered no other way to send the code.");

        var result = await ContinueLoginAsync(string.Empty).ConfigureAwait(false);
        if (result == WTelegramLoginStep.VerificationCode)
            return _lastCodeDelivery;

        throw UnsupportedStep(result);
    }

    public async Task<DtoUser?> AcceptCode(string? receivedCode, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await ContinueLoginAsync(receivedCode).ConfigureAwait(false);
        if (_client.User is not null)
            return _client.User.ToDtoUser();

        if (result == WTelegramLoginStep.Password)
            throw new PasswordRequiredException { Hint = _passwordHint };

        // WTelegramClient swallows PHONE_CODE_INVALID and re-prompts with "verification_code" instead of throwing.
        if (result == WTelegramLoginStep.VerificationCode)
            throw new InvalidVerificationCodeException();

        throw UnsupportedStep(result);
    }

    public async Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await ContinueLoginAsync(password).ConfigureAwait(false);
        if (_client.User is not null)
            return _client.User.ToDtoUser();

        // Login echoing "password" back means the 2FA password was wrong.
        if (result == WTelegramLoginStep.Password)
            throw new InvalidPasswordException();

        throw UnsupportedStep(result);
    }

    // The client would take the next code typed for what this step asks, a new account's name among others.
    private SignInRejectedException UnsupportedStep(string step)
    {
        _isLoginUnderway = false;
        return SignInErrorClassifier.UnsupportedStep(step);
    }

#pragma warning restore MA0027

    public void Dispose() => _client.OnOther -= OnSignInDetails;
}

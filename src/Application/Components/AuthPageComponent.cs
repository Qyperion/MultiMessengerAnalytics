using AntDesign;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components;

public abstract class AuthPageComponent<TProvider> : SignInStepComponent where TProvider : class, IAuthProvider
{
    private bool _errorShown;

    protected override void OnParametersSet()
    {
        if (Error is { } error)
            ShowFieldMessages([error]);
        else if (_errorShown)
            ShowFieldMessages([]);

        _errorShown = Error is not null;
    }

    /// <summary>A FormItem <c>ValidateStatus</c> binding would override the status the form's checks set.</summary>
    protected abstract void ShowFieldMessages(string[] messages);

    protected async Task OnProceed()
    {
        if (CreateAuthProvider() is not { } authProvider)
        {
            Log.Warning("AuthPageComponent<{TypeName}>.OnProceed: the form is incomplete", typeof(TProvider).Name);
            await NotifyAsync("Please fill in the form before continuing.", NotificationType.Error);
            return;
        }

        await ProceedWith(authProvider);
    }

    /// <summary>Null when the input is incomplete.</summary>
    protected abstract TProvider? CreateAuthProvider();
}

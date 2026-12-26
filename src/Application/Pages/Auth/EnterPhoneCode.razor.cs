using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using System.ComponentModel.DataAnnotations;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class EnterPhoneCodeComponent : AuthFormPageComponent<PhoneCodeAuthProvider, EnterPhoneCodeComponent.FormModel>, IDisposable
{
    private static readonly TimeSpan CountdownStep = TimeSpan.FromSeconds(1);

    private Timer? _countdown;
    private VerificationCodeRule? _shownRule;

    // The field keeps what is typed in it: the form's model takes the code only once it goes, because each new value of
    // the model draws the field anew and overwrites the keys still on their way to a busy host.
    private string? _typedCode;

    public EnterPhoneCodeComponent() => CodeRules = [new FormValidationRule { Validator = CheckCode }];

    [Parameter]
    public string? Phone { get; set; }

    [Parameter, EditorRequired]
    public string Messenger { get; set; } = ProviderProfile.UnnamedMessenger;

    [Parameter]
    public CodeDelivery? Delivery { get; set; }

    [Parameter]
    public bool Resending { get; set; }

    [Parameter]
    public EventCallback OnResend { get; set; }

    public sealed class FormModel
    {
        public string? Code { get; set; }
    }

    /// <summary>One array for the whole step: the form item takes its rules once, so the check reads the delivery of
    /// the moment, which a resend may change.</summary>
    protected FormValidationRule[] CodeRules { get; }

    protected VerificationCodeRule Rule => VerificationCodeRule.For(Delivery);

    protected override string FieldName => nameof(FormModel.Code);

    protected string MaskedPhone => PhoneNumber.Masked(Phone ?? string.Empty);

    protected InputType CodeInputType => Rule.IsText ? InputType.Text : InputType.Tel;

    protected IReadOnlyDictionary<string, object> CodeInputAttributes =>
        Rule.IsText ? SignInAutocomplete.OneTimeText : SignInAutocomplete.OneTimeCode;

    protected TimeSpan ResendWait => Delivery is { } delivery
        ? delivery.ResendAvailableAtUtc - DateTime.UtcNow
        : TimeSpan.Zero;

    protected bool IsBusy => IsProceeding || Resending;

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // A message of the rule a resend replaced would contradict the hint of the new one.
        if (_shownRule is { } shownRule && shownRule != Rule && Error is null)
            ShowFieldMessages([]);
        _shownRule = Rule;

        if (Delivery?.ResendChannel is not null && ResendWait > TimeSpan.Zero)
            StartCountdown();
    }

    // AntDesign's Input reports its value only on blur or Enter, so the code is read from each keystroke instead.
    protected async Task OnCodeInput(ChangeEventArgs args)
    {
        _typedCode = args.Value as string;
        await ClearError();
        if (!Rule.IsComplete(_typedCode))
            return;

        Model.Code = _typedCode;
        Form?.Submit();
    }

    protected Task Resend() => IsBusy || ResendWait > TimeSpan.Zero ? Task.CompletedTask : OnResend.InvokeAsync();

    protected override PhoneCodeAuthProvider? CreateAuthProvider()
    {
        return Rule.Code(_typedCode) is { } code && Phone is { } phone
            ? new PhoneCodeAuthProvider(phone) { Code = code }
            : null;
    }

    // Reads the field, not the model: Enter sends a code the model has not taken yet.
    private ValidationResult? CheckCode(FormValidationContext context) =>
        Rule.Code(_typedCode) is null ? new ValidationResult(Rule.Message, [context.FieldName]) : null;

    private void StartCountdown()
    {
        _countdown ??= new Timer(_ => _ = InvokeAsync(OnCountdownTick));
        _countdown.Change(CountdownStep, CountdownStep);
    }

    private void OnCountdownTick()
    {
        if (ResendWait <= TimeSpan.Zero)
            _countdown?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        StateHasChanged();
    }

    public void Dispose()
    {
        _countdown?.Dispose();
        GC.SuppressFinalize(this);
    }
}

using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

[AttributeUsage(AttributeTargets.Property)]
public sealed class PhoneNumberInputAttribute() : SignInInputAttribute(Message)
{
    public const string Message = "Enter the number with its country code, e.g. 380 XX XXX XX XX.";

    protected override bool Accepts(string input) => SignInInput.PhoneDigits(input) is not null;
}

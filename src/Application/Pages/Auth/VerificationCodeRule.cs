using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>How the code of one delivery is typed: the hint under the field, the check, its message and the code sent
/// all follow it, so a resend that changes the way changes them together.</summary>
/// <param name="Length">Null for a code of words, and for digits whose count the provider did not tell.</param>
public sealed record VerificationCodeRule(int? Length, bool IsText)
{
    public static VerificationCodeRule For(CodeDelivery? delivery) =>
        delivery is { CodeIsText: true } ? new(Length: null, IsText: true) : new(delivery?.CodeLength, IsText: false);

    /// <summary>Null for input this rule does not take.</summary>
    public string? Code(string? raw) => IsText ? SignInInput.CodeText(raw) : SignInInput.CodeDigits(raw, Length);

    /// <summary>Only a code of a known length goes as soon as it is typed; any other waits for Enter.</summary>
    public bool IsComplete(string? raw) => Length is not null && Code(raw) is not null;

    public string Hint => IsText ? "The code is a word or a phrase from the SMS. Type it as it is written and press Enter."
        : Length is { } length ? $"The code is {length} digits and may start with 0. It is checked as soon as it is complete."
        : "Type the code and press Enter.";

    public string Message => IsText ? "Enter the word or phrase from the SMS."
        : Length is { } length ? $"Enter the {length}-digit code you were sent."
        : "Enter the digits of the code you were sent.";
}

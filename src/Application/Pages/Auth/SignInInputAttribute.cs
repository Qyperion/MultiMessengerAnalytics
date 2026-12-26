using System.ComponentModel.DataAnnotations;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>Empty passes: <see cref="RequiredAttribute"/> reports it, so an empty field shows one message.</summary>
public abstract class SignInInputAttribute : ValidationAttribute
{
    // AntDesign's form writes ErrorMessage back onto the attribute before formatting a failure; a message given to the
    // base constructor is not in ErrorMessage, so that write would erase it and formatting would throw.
    protected SignInInputAttribute(string message) => ErrorMessage = message;

    public sealed override bool IsValid(object? value) =>
        value is not string input || string.IsNullOrWhiteSpace(input) || Accepts(input);

    protected abstract bool Accepts(string input);
}

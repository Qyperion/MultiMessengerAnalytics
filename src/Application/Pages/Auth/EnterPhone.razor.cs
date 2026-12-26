using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class EnterPhoneComponent : AuthFormPageComponent<PhoneAuthProvider, EnterPhoneComponent.FormModel>
{
    [Parameter, EditorRequired]
    public string Messenger { get; set; } = ProviderProfile.UnnamedMessenger;

    public sealed class FormModel
    {
        [Required(ErrorMessage = PhoneNumberInputAttribute.Message), DisplayName("Phone number")]
        [PhoneNumberInput]
        public string? PhoneNumber { get; set; }
    }

    protected override string FieldName => nameof(FormModel.PhoneNumber);

    protected override PhoneAuthProvider? CreateAuthProvider()
    {
        return SignInInput.PhoneDigits(Model.PhoneNumber) is { } digits ? new PhoneAuthProvider("+" + digits) : null;
    }
}

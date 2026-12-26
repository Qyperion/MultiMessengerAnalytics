using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class EnterPasswordComponent : AuthFormPageComponent<PasswordAuthProvider, EnterPasswordComponent.FormModel>
{
    [Parameter]
    public string? Phone { get; set; }

    [Parameter]
    public string? Hint { get; set; }

    [Parameter, EditorRequired]
    public string Messenger { get; set; } = ProviderProfile.UnnamedMessenger;

    public sealed class FormModel
    {
        [Required(ErrorMessage = "Password is required"), DisplayName("Password")]
        public string Password { get; set; } = string.Empty;
    }

    protected override string FieldName => nameof(FormModel.Password);

    protected override PasswordAuthProvider? CreateAuthProvider()
    {
        return !string.IsNullOrEmpty(Model.Password) && Phone is { } phone
            ? new PasswordAuthProvider(phone) { Password = Model.Password }
            : null;
    }
}

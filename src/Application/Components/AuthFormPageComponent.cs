using AntDesign;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Components;

public abstract class AuthFormPageComponent<TProvider, TModel> : AuthPageComponent<TProvider>
    where TProvider : class, IAuthProvider
    where TModel : class, new()
{
    protected Form<TModel>? Form { get; set; }

    protected TModel Model { get; } = new();

    protected abstract string FieldName { get; }

    protected sealed override void ShowFieldMessages(string[] messages) =>
        Form?.SetValidationMessages(FieldName, messages);
}

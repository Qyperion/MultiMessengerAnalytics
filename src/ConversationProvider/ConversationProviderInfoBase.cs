using MultiMessengerAnalytics.ConversationProvider.Extensions;

namespace MultiMessengerAnalytics.ConversationProvider;

public abstract class ConversationProviderInfoBase(
    string providerName, string messengerName, string? imageFileName, string signInHint, bool acceptsOwnApiCredentials = false)
    : IConversationProviderInfo
{
    public string ProviderName => providerName;

    public string MessengerName => messengerName;

    public string? ImageSrc => imageFileName is null ? null : field ??= ImageExtensions.LoadImageDataUri(imageFileName);

    public string SignInTitle => ImportsFile ? FileImportGuide.SignInTitle : $"Sign in with {providerName}";

    public string SignInHint => signInHint;

    public bool AcceptsOwnApiCredentials => acceptsOwnApiCredentials;

    public bool ImportsFile => ImportGuide is not null;

    public virtual FileImportGuide? ImportGuide => null;
}

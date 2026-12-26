namespace MultiMessengerAnalytics.ConversationProvider;

public interface IConversationProviderInfo
{
    string ProviderName { get; }

    /// <summary>Which messenger this way in is of: the sign-in page offers the messengers first and the ways into the
    /// chosen one after.</summary>
    string MessengerName { get; }

    /// <summary>Null for a way in without a logo of its own; the sign-in page draws a glyph instead.</summary>
    string? ImageSrc { get; }

    /// <summary>What the sign-in page calls this way in: "Sign in with Telegram".</summary>
    string SignInTitle { get; }

    string SignInHint { get; }
    bool AcceptsOwnApiCredentials { get; }

    /// <summary>The way in is a file the user chooses, not an account they sign in to.</summary>
    bool ImportsFile { get; }

    /// <summary>What the file step says; null unless <see cref="ImportsFile"/>.</summary>
    FileImportGuide? ImportGuide { get; }
}

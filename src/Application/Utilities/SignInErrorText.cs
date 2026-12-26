using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class SignInErrorText
{
    public const string Unexpected = "Sign-in failed unexpectedly. Try again.";

    public const string FileNotDelivered = "The file did not reach the app. Choose it again.";

    /// <param name="guide">The file guide of the provider that turned a file down; without it such a failure has no
    /// words of its own.</param>
    public static string? Describe(Exception exception, string providerName, FileImportGuide? guide = null) => exception switch
    {
        InvalidVerificationCodeException => "Incorrect verification code. Try again.",
        InvalidPasswordException => "Incorrect password. Try again.",
        SignInRejectedException rejection => Describe(rejection, providerName),
        FileImportRejectedException rejection => guide is null ? null : Describe(rejection, guide),
        NoFileTakenException none => guide is null ? null : Describe(none, guide),
        // An import connects to nothing: its I/O failure is of the disk.
        _ when guide is null && ConnectivityFault.IsTransient(exception) => "Connection failed. Check your internet connection and try again.",
        _ => null,
    };

    private static string Describe(SignInRejectedException rejection, string providerName) => rejection.Reason switch
    {
        SignInRejection.InvalidPhone => $"{providerName} does not know this number. Check it and include the country code.",
        SignInRejection.BannedPhone => $"{providerName} has blocked this number.",
        SignInRejection.TooManyAttempts => rejection.RetryAfter is { } wait
            ? $"Too many attempts. Try again in {DurationFormat.FromSeconds(wait.TotalSeconds)}."
            : "Too many attempts. Try again later.",
        SignInRejection.CodeExpired => "This code has expired. Go back with “Use another number” to get a new one.",
        SignInRejection.UnsupportedStep => rejection.Step is { } step
            ? $"{providerName} asks for a sign-in step this app does not support yet ({step})."
            : $"{providerName} asks for a sign-in step this app does not support yet.",
        SignInRejection.InvalidApiCredentials =>
            $"{providerName} refuses the API ID of this sign-in. Go back and enter your own under “Advanced”, or check the one you entered.",
        _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection.Reason, "Unknown sign-in rejection."),
    };

    private static string Describe(NoFileTakenException none, FileImportGuide guide) =>
        $"None of the {NumberFormat.Integer(none.LeftOut.Count)} files can be imported. "
        + string.Join(' ', none.LeftOut.Select(file => $"{FileImportText.NameOf(file)}: {Describe(file.Reason, guide)}"));

    /// <summary>Why a file of the guide's provider is turned down, in its words.</summary>
    public static string Describe(FileImportRejectedException rejection, FileImportGuide guide) => rejection.Reason switch
    {
        FileImportRejection.WrongFileType => guide.WrongFileType,
        FileImportRejection.UnknownContent => guide.UnknownContent,
        FileImportRejection.OtherExportFormat => guide.OtherExportFormat ?? guide.UnknownContent,
        FileImportRejection.UnreadableDates => guide.UnreadableDates ?? guide.UnknownContent,
        FileImportRejection.OtherLanguage => guide.OtherLanguage ?? guide.UnknownContent,
        FileImportRejection.OtherMessenger => guide.OtherMessenger ?? guide.UnknownContent,
        FileImportRejection.Damaged => rejection.ConversationName is { Length: > 0 } chat
            ? $"The export is cut off or damaged in the chat “{chat}”. {guide.MakeAgain}"
            : Damaged(guide),
        FileImportRejection.Repacked => guide.Repacked ?? Damaged(guide),
        FileImportRejection.Unpacked => guide.Unpacked ?? guide.UnknownContent,
        FileImportRejection.NothingToImport => rejection.Contents switch
        {
            { IsSingleChat: true } contents =>
                $"{OnlyChatOf(contents) ?? "This chat is of a kind the app does not know."} {guide.NothingInOneChat}",
            { } contents when FileImportText.Skipped(contents) is { } skipped =>
                $"The export holds no chats this app analyzes, only {skipped}. {guide.NothingInAccount}",
            _ => $"The export holds no chats. {guide.NothingInAccount}",
        },
        FileImportRejection.AnotherAccount => rejection.AccountName is { Length: > 0 } account
            ? $"This export is of another account, {account}. To see it, sign in with it as another account."
            : "This export is of another account. To see it, sign in with it as another account.",
        FileImportRejection.SameChatLater => "A file chosen after it holds the same chat, and that one is taken.",
        _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection.Reason, "Unknown file import rejection."),
    };

    private static string Damaged(FileImportGuide guide) => $"The export is cut off or damaged. {guide.MakeAgain}";

    private static string? OnlyChatOf(FileImportSummary contents) =>
        contents.Skipped.FirstOrDefault(skip => skip is { Count: > 0, AsOnlyChat: not null })?.AsOnlyChat;
}

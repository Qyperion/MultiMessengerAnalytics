using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

/// <summary>None of the files chosen together could be imported; each says why in <see cref="LeftOut"/>.</summary>
public sealed class NoFileTakenException(IReadOnlyList<FileImportLeftOut> leftOut)
    : Exception($"None of the {leftOut.Count} files chosen together can be imported.")
{
    public IReadOnlyList<FileImportLeftOut> LeftOut { get; } = leftOut;
}

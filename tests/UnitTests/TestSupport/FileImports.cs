using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>What a test of an import does with a provider: open it over a session's store, hand it a file, and see
/// the file imported or turned down.</summary>
internal static class FileImports
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>Reads what the provider's store keeps, as its factory does before serving it.</summary>
    public static async Task<TProvider> OpenAsync<TProvider>(TProvider provider)
        where TProvider : FileImportDataProvider
    {
        await provider.LoadAsync(Cancellation);
        return provider;
    }

    /// <summary>The file is taken at once: it tells its owner, and the provider has no corpus to review it over.</summary>
    public static async Task<TProvider> ImportedAsync<TProvider>(TProvider provider, FileImportAuthProvider file)
        where TProvider : FileImportDataProvider
    {
        (await provider.GetNextAuthProvider(file, Cancellation)).Should().BeOfType<FileImportedAuthProvider>();
        return provider;
    }

    public static async Task<FileImportRejectedException> RejectionAsync(FileImportDataProvider provider, FileImportAuthProvider file)
    {
        var reading = () => provider.GetNextAuthProvider(file, Cancellation);
        return (await reading.Should().ThrowAsync<FileImportRejectedException>()).Which;
    }

    /// <summary>The file's lines, of a test format that writes one record a line, blank lines left out.</summary>
    public static async Task<string[]> LinesOfAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        return (await reader.ReadToEndAsync(cancellationToken)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The moment an export writes as milliseconds since the epoch.</summary>
    public static DateTime At(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
}

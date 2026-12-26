using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What a format's provider gives the steps of a sign-in, which are the same for every format: its reader and
/// its own words.</summary>
internal interface IFileImportFormat
{
    /// <inheritdoc cref="ProviderProfile.SourceName"/>
    string SourceName { get; }

    /// <inheritdoc cref="FileImportDataProvider.OwnerlessName"/>
    string OwnerlessName { get; }

    /// <inheritdoc cref="ExportFileReader"/>
    Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken);

    /// <inheritdoc cref="FileImportDataProvider.Describe"/>
    FileImportSummary Describe(ExportSummary summary);
}

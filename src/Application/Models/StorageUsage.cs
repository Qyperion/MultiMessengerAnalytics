using MultiMessengerAnalytics.Domain;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record StorageUsage(
    ByteSize Total,
    ByteSize DownloadedChats,
    ByteSize ImportedExports,
    ByteSize GlobalSummaries,
    ByteSize Diagnostics,
    ByteSize WindowCache)
{
    /// <param name="summaries">Kept inside the cache file, as <paramref name="importedExports"/> are; the rest of that
    /// file counts toward the chats.</param>
    public static StorageUsage Of(DataFolderFiles files, ByteSize summaries, ByteSize importedExports)
    {
        var summariesInCache = summaries < files.Cache ? summaries : files.Cache;
        var rest = files.Cache - summariesInCache;
        var exportsInCache = importedExports < rest ? importedExports : rest;
        return new StorageUsage(files.Total, rest - exportsInCache, exportsInCache, summariesInCache, files.Diagnostics, files.WindowCache);
    }

    public bool HasImportedExports => ImportedExports > ByteSize.Zero;

    public bool HasWindowCache => WindowCache > ByteSize.Zero;
}

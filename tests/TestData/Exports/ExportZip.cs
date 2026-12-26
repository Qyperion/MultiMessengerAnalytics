using System.IO.Compression;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>A ZIP archive of an export, its entries in the order given and every entry dated alike, so the same entries
/// give the same bytes.</summary>
internal static class ExportZip
{
    private static readonly DateTimeOffset EntryTime = new(2025, 11, 28, 20, 30, 0, TimeSpan.Zero);

    public static byte[] Of(IEnumerable<(string Name, byte[] Content)> entries)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = EntryTime;
                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return buffer.ToArray();
    }
}

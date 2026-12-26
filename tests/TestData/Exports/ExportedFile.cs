namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>A file of an export as the user would choose it: its name, its type and its bytes.</summary>
public sealed record ExportedFile(string Name, string MimeType, byte[] Content)
{
    public const string ZipType = "application/zip";
    public const string TextType = "text/plain";
}

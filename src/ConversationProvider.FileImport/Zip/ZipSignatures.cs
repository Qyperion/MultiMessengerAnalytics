namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

internal static class ZipSignatures
{
    public const int Length = 4;

    public const uint LocalHeader = 0x04034b50;
    public const uint DataDescriptor = 0x08074b50;
    public const uint CentralDirectory = 0x02014b50;
    public const uint EndOfCentralDirectory = 0x06054b50;
    public const uint Zip64EndOfCentralDirectory = 0x06064b50;

    /// <summary>The record that ends an archive without a comment.</summary>
    public const int EndOfCentralDirectoryLength = 22;

    public static ReadOnlySpan<byte> DataDescriptorBytes => "PK\x07\x08"u8;

    /// <summary>Whether the list of contents, which ends the entries, begins with it.</summary>
    public static bool BeginsListOfContents(uint signature) =>
        signature is CentralDirectory or EndOfCentralDirectory or Zip64EndOfCentralDirectory;
}

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What a profile tells of a kind of data an export leaves out the same way whatever its format.</summary>
public static class FileImportNotes
{
    /// <param name="sourceName">As the profile names its source, such as “An Instagram export”.</param>
    public static string AlbumsAsOnePhoto(string sourceName) =>
        $"{sourceName} keeps photos sent together as one message, so albums are left out and such a message counts as one photo.";
}

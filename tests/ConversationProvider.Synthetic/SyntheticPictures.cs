namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

/// <summary>A few tiny pictures shipped with the provider, one picked by an id: what it answers for a photo, a sticker
/// and the preview of an attachment.</summary>
internal static class SyntheticPictures
{
    private const string Folder = "Pictures/";

    // Every fourth one has no photo, as some people and chats never set one.
    private const int WithoutPhotoEvery = 4;

    private static readonly byte[][] Pictures = Load();

    public static byte[] PhotoOf(long id) => id % WithoutPhotoEvery == WithoutPhotoEvery - 1 ? [] : PictureOf(id);

    public static byte[] PictureOf(long id) => [.. Pictures[(int)(Math.Abs(id) % Pictures.Length)]];

    private static byte[][] Load()
    {
        var assembly = typeof(SyntheticPictures).Assembly;
        return
        [
            .. assembly.GetManifestResourceNames()
                .Where(name => name.StartsWith(Folder, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(name =>
                {
                    using var stream = assembly.GetManifestResourceStream(name)
                        ?? throw new InvalidOperationException($"The picture {name} is missing from the provider.");
                    using var bytes = new MemoryStream();
                    stream.CopyTo(bytes);
                    return bytes.ToArray();
                }),
        ];
    }
}

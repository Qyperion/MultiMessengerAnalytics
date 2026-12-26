namespace MultiMessengerAnalytics.Hosting.Services;

/// <summary>The user's own folder for saved files, filled as a browser fills it: a name already taken gets a number.</summary>
public sealed class DownloadsFolder(string path)
{
    private const string NamelessFile = "download";

    private const char Replacement = '_';

    // What Windows refuses, macOS with it: a colon is a slash to Finder, and a file may be handed on to Windows.
    private const string Refused = "/\\:*?\"<>|";

    public static DownloadsFolder OfUser { get; } = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));

    /// <param name="fileName">As the page gives it: whatever would lead out of the folder is replaced.</param>
    /// <returns>The name the file got.</returns>
    public async Task<string> SaveAsync(string fileName, Stream content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(path);
        var file = CreateFile(SafeName(fileName));
        try
        {
            await using (file.ConfigureAwait(false))
                await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            File.Delete(file.Name);
            throw;
        }

        return Path.GetFileName(file.Name);
    }

    private FileStream CreateFile(string name)
    {
        for (var copy = 0; ; copy++)
        {
            var candidate = copy == 0 ? name : $"{Path.GetFileNameWithoutExtension(name)} ({copy}){Path.GetExtension(name)}";
            var target = Path.Combine(path, candidate);
            try
            {
                return new FileStream(target, FileMode.CreateNew, FileAccess.Write);
            }
            catch (IOException) when (File.Exists(target))
            {
                // Taken: the next number.
            }
        }
    }

    // A leading dot would hide the file from its user.
    private static string SafeName(string fileName)
    {
        var name = string.Concat(fileName.Select(character => char.IsControl(character) || Refused.Contains(character) ? Replacement : character));
        name = name.TrimStart('.').Trim();
        return name.Length > 0 ? name : NamelessFile;
    }
}

using System.Security.Cryptography;

namespace MultiMessengerAnalytics.Hosting.Settings;

// The key that signs the session tokens lies in the data folder, made on the first start: every installation has a
// key of its own, and the hosts that share a folder share its sessions and so its key.
internal static class JwtKeyFile
{
    private const int KeyBytes = 64;

    public static string ReadOrCreate(string path)
    {
        var exists = File.Exists(path);
        if (exists && Read(path) is { } key)
            return key;

        new FileInfo(path).Directory?.Create();
        var draft = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(draft, Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes)));
        try
        {
            // A file that holds no key (cut short by a crash) gives way; a key another host wrote meanwhile does not.
            if (exists)
                File.Move(draft, path, overwrite: true);
            else
                PutInPlace(draft, path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && File.Exists(path))
        {
        }
        finally
        {
            File.Delete(draft);
        }

        return Read(path) ?? throw new InvalidOperationException($"The file {path} holds no key to sign the session tokens.");
    }

    // Outside Windows a move looks for the file first and renames over it after, so it would replace a key that came in
    // between; a link is refused by the file itself. A disk without hard links (exFAT) has only the move.
    private static void PutInPlace(string draft, string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            try
            {
                File.CreateHardLink(path, draft);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && !File.Exists(path))
            {
            }
        }

        File.Move(draft, path, overwrite: false);
    }

    private static string? Read(string path)
    {
        // The host that renames the file into place holds it a moment longer, and a reader that shares less is refused.
        using var reader = new StreamReader(path, new FileStreamOptions { Share = FileShare.ReadWrite | FileShare.Delete });
        var key = reader.ReadToEnd().Trim();
        return key.Length >= SharedSettingsValidator.MinJwtKeyLength && key.All(IsBase64Char) ? key : null;
    }

    private static bool IsBase64Char(char c) => char.IsAsciiLetterOrDigit(c) || c is '+' or '/' or '=';
}

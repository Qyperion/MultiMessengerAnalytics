using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;

/// <summary>A PBKDF2 derivation takes tens of milliseconds and a chat is hundreds of entries, so keys are cached per
/// decryption key and salt, and one process writes with one salt per decryption key.</summary>
public sealed class AesKeyCache
{
    public const int SaltSize = 16;
    private const int KeySize = 32;
    private const int KdfIterations = 100_000;

    // AES-GCM with random 96-bit nonces is safe for about 2^32 entries under one key, far more than one process writes.
    private readonly ConcurrentDictionary<string, byte[]> _writeSalts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string DecryptionKey, UInt128 Salt), byte[]> _keys = new();

    public byte[] WriteSaltFor(string decryptionKey) =>
        _writeSalts.GetOrAdd(decryptionKey, static _ => RandomNumberGenerator.GetBytes(SaltSize));

    public byte[] KeyFor(string decryptionKey, ReadOnlySpan<byte> salt) => _keys.GetOrAdd(
        (decryptionKey, BinaryPrimitives.ReadUInt128LittleEndian(salt)),
        static entry => Derive(entry.DecryptionKey, entry.Salt));

    private static byte[] Derive(string decryptionKey, UInt128 salt)
    {
        Span<byte> saltBytes = stackalloc byte[SaltSize];
        BinaryPrimitives.WriteUInt128LittleEndian(saltBytes, salt);

        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(decryptionKey),
            saltBytes,
            KdfIterations,
            HashAlgorithmName.SHA256,
            KeySize);
    }
}

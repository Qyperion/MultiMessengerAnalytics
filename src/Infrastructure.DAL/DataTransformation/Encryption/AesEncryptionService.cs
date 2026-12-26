using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Security.Cryptography;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;

public class AesEncryptionService(IUserWrapper userWrapper, AesKeyCache keyCache) : IEncryptionService
{
    private const int SaltSize = AesKeyCache.SaltSize;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public byte[] Encrypt(byte[] plainBytes)
    {
        var decryptionKey = DecryptionKey;
        var salt = keyCache.WriteSaltFor(decryptionKey);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var cipherText = new byte[plainBytes.Length];
        var key = keyCache.KeyFor(decryptionKey, salt);

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipherText, tag);

        return [.. salt, .. nonce, .. tag, .. cipherText];
    }

    public byte[] Decrypt(byte[] encryptedBytes)
    {
        if (encryptedBytes.Length < SaltSize + NonceSize + TagSize)
            throw new CryptographicException("Encrypted payload is too short.");

        ReadOnlySpan<byte> bytes = encryptedBytes;
        var salt = bytes[..SaltSize];
        var nonce = bytes.Slice(SaltSize, NonceSize);
        var tag = bytes.Slice(SaltSize + NonceSize, TagSize);
        var cipherText = bytes[(SaltSize + NonceSize + TagSize)..];
        var plainBytes = new byte[cipherText.Length];
        var key = keyCache.KeyFor(DecryptionKey, salt);

        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipherText, tag, plainBytes);

        return plainBytes;
    }

    private string DecryptionKey => userWrapper.User?.DecryptionKey
        ?? throw new InvalidOperationException("Cannot derive the AES key without an authenticated user decryption key.");
}

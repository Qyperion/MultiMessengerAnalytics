using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation.Encryption;

public class AesEncryptionServiceTests
{
    [Fact]
    public void Encrypt_WithSamePlaintext_ProducesDifferentCiphertexts()
    {
        // Arrange
        var service = CreateService();
        var plainBytes = Encoding.UTF8.GetBytes("same Telegram message payload");

        var first = service.Encrypt(plainBytes);

        // Act
        var second = service.Encrypt(plainBytes);

        // Assert
        first.Should().NotEqual(second);
        service.Decrypt(first).Should().Equal(plainBytes);
        service.Decrypt(second).Should().Equal(plainBytes);
    }

    [Theory]
    [MemberData(nameof(RoundtripPayloads))]
    public void EncryptAndDecrypt_RoundTripsPayload(byte[] plainBytes)
    {
        // Arrange
        var service = CreateService();

        var encryptedBytes = service.Encrypt(plainBytes);

        // Act
        var decryptedBytes = service.Decrypt(encryptedBytes);

        // Assert
        decryptedBytes.Should().Equal(plainBytes);
    }

    [Fact]
    public void Encrypt_WithNonEmptyPayload_DoesNotReturnPlainBytes()
    {
        // Arrange
        var service = CreateService();
        var plainBytes = Encoding.UTF8.GetBytes("secret payload");

        // Act
        var encryptedBytes = service.Encrypt(plainBytes);

        // Assert
        encryptedBytes.Should().NotEqual(plainBytes);
    }

    [Fact]
    public void Decrypt_WithTamperedCiphertext_ThrowsCryptographicException()
    {
        // Arrange
        var service = CreateService();
        var encryptedBytes = service.Encrypt(Encoding.UTF8.GetBytes("tamper-proof payload"));
        encryptedBytes[^1] ^= 0x01;

        // Act
        var act = () => service.Decrypt(encryptedBytes);

        // Assert
        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Decrypt_WithDifferentUserKey_ThrowsCryptographicException()
    {
        // Arrange
        var encryptedBytes = CreateService("correct-key").Encrypt(Encoding.UTF8.GetBytes("secret payload"));
        var wrongKeyService = CreateService("wrong-key");

        // Act
        var act = () => wrongKeyService.Decrypt(encryptedBytes);

        // Assert
        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Decrypt_WithAnotherUserKeyOfTheSameProcess_ThrowsCryptographicException()
    {
        // Arrange
        var keyCache = new AesKeyCache();
        var encryptedBytes = CreateService("correct-key", keyCache).Encrypt(Encoding.UTF8.GetBytes("secret payload"));
        var otherSessionService = CreateService("wrong-key", keyCache);

        // Act
        var act = () => otherSessionService.Decrypt(encryptedBytes);

        // Assert
        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Decrypt_EntryWithASaltOfItsOwn_ReadsBack()
    {
        // Arrange
        var plainBytes = Encoding.UTF8.GetBytes("entry with a salt of its own");
        var encryptedBytes = EncryptWithEntrySalt(plainBytes, DefaultDecryptionKey);

        // Act
        var decryptedBytes = CreateService().Decrypt(encryptedBytes);

        // Assert
        decryptedBytes.Should().Equal(plainBytes);
    }

    [Fact]
    public void Decrypt_AfterProcessRestart_ReadsEntriesOfThePreviousProcess()
    {
        // Arrange
        var plainBytes = Encoding.UTF8.GetBytes("written before the restart");
        var encryptedBytes = CreateService(keyCache: new AesKeyCache()).Encrypt(plainBytes);
        var restartedService = CreateService(keyCache: new AesKeyCache());

        // Act
        var decryptedBytes = restartedService.Decrypt(encryptedBytes);

        // Assert
        decryptedBytes.Should().Equal(plainBytes);
    }

    [Fact]
    public void Encrypt_InOneProcess_SharesOneSaltPerUserKey()
    {
        // Arrange
        var keyCache = new AesKeyCache();
        var plainBytes = Encoding.UTF8.GetBytes("payload");
        var first = CreateService("first-key", keyCache).Encrypt(plainBytes);
        var otherKey = CreateService("second-key", keyCache).Encrypt(plainBytes);

        // Act
        var second = CreateService("first-key", keyCache).Encrypt(plainBytes);

        // Assert
        second[..AesKeyCache.SaltSize].Should().Equal(first[..AesKeyCache.SaltSize]);
        otherKey[..AesKeyCache.SaltSize].Should().NotEqual(first[..AesKeyCache.SaltSize]);
    }

    public static TheoryData<byte[]> RoundtripPayloads =>
    [
        Array.Empty<byte>(),
        Encoding.UTF8.GetBytes("non-empty payload"),
    ];

    private const string DefaultDecryptionKey = "unit-test-decryption-key";

    /// <summary>The per-entry-salt layout many entries in the on-disk cache still hold.</summary>
    private static byte[] EncryptWithEntrySalt(byte[] plainBytes, string decryptionKey)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cipherText = new byte[plainBytes.Length];
        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(decryptionKey), salt, 100_000, HashAlgorithmName.SHA256, 32);

        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plainBytes, cipherText, tag);

        return [.. salt, .. nonce, .. tag, .. cipherText];
    }

    private static AesEncryptionService CreateService(string decryptionKey = DefaultDecryptionKey, AesKeyCache? keyCache = null)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Sid, Guid.NewGuid().ToString()),
            new Claim(CustomClaimTypes.DecryptionKey, decryptionKey),
        ],
        authenticationType: "UnitTests");

        return new AesEncryptionService(
            new UserWrapper
            {
                User = new UserPrincipal(identity),
            },
            keyCache ?? new AesKeyCache());
    }
}

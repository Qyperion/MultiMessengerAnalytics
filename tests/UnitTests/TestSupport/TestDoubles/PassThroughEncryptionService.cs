using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class PassThroughEncryptionService : IEncryptionService
{
    public byte[] Encrypt(byte[] plainBytes) => plainBytes;

    public byte[] Decrypt(byte[] encryptedBytes) => encryptedBytes;
}

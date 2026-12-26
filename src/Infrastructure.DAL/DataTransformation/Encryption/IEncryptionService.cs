namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;

public interface IEncryptionService
{
    byte[] Encrypt(byte[] plainBytes);

    byte[] Decrypt(byte[] encryptedBytes);
}

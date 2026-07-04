using System.Security.Cryptography;
using System.Text;

namespace PassKeeper.Gtk.Services;

public static class AesEncryption
{
    private const int KeySizeBytes = 32; // 256 bits
    private const int NonceSizeBytes = 12; // recommended AES-GCM nonce size
    private const int TagSizeBytes = 16;
    private const int SaltSizeBytes = 16;
    private const int Iterations = 100_000;

    public static byte[] Encrypt(string plainText, char[]? password)
    {
        if (password is null) throw new ArgumentException("Password must not be empty.", nameof(password));

        var keyMaterial = Encoding.UTF8.GetBytes(password);
        try
        {
            return Encrypt(plainText, keyMaterial);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyMaterial);
        }
    }

    public static string Decrypt(byte[] combined, char[]? password)
    {
        if (password is null) throw new ArgumentException("Password must not be empty.", nameof(password));

        var keyMaterial = Encoding.UTF8.GetBytes(password);
        try
        {
            return Decrypt(combined, keyMaterial);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyMaterial);
        }
    }

    public static byte[] Encrypt(string plainText, byte[]? keyMaterial)
    {
        if (plainText is null) throw new ArgumentNullException(nameof(plainText));
        if (keyMaterial is null || keyMaterial.Length == 0)
            throw new ArgumentException("Key material must not be empty.", nameof(keyMaterial));

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var key = DeriveKey(keyMaterial, salt, KeySizeBytes);

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSizeBytes);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSizeBytes];

        try
        {
            using var aesGcm = new AesGcm(key, TagSizeBytes);
            aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainBytes);
        }

        var result = new byte[salt.Length + nonce.Length + tag.Length + cipherBytes.Length];
        var offset = 0;
        Buffer.BlockCopy(salt, 0, result, offset, salt.Length); offset += salt.Length;
        Buffer.BlockCopy(nonce, 0, result, offset, nonce.Length); offset += nonce.Length;
        Buffer.BlockCopy(tag, 0, result, offset, tag.Length); offset += tag.Length;
        Buffer.BlockCopy(cipherBytes, 0, result, offset, cipherBytes.Length);
        return result;
    }

    // Decrypt(salt+nonce+tag+ciphertext, keyMaterial) -> plaintext
    public static string Decrypt(byte[] combined, byte[]? keyMaterial)
    {
        if (combined is null) throw new ArgumentNullException(nameof(combined));
        if (keyMaterial is null || keyMaterial.Length == 0)
            throw new ArgumentException("Key material must not be empty.", nameof(keyMaterial));

        var minLength = SaltSizeBytes + NonceSizeBytes + TagSizeBytes;
        if (combined.Length < minLength) throw new ArgumentException("Invalid cipher data", nameof(combined));

        var salt = new byte[SaltSizeBytes];
        Buffer.BlockCopy(combined, 0, salt, 0, salt.Length);

        var nonce = new byte[NonceSizeBytes];
        Buffer.BlockCopy(combined, salt.Length, nonce, 0, nonce.Length);

        var tag = new byte[TagSizeBytes];
        Buffer.BlockCopy(combined, salt.Length + nonce.Length, tag, 0, tag.Length);

        var cipherLength = combined.Length - salt.Length - nonce.Length - tag.Length;
        var cipherBytes = new byte[cipherLength];
        Buffer.BlockCopy(combined, salt.Length + nonce.Length + tag.Length, cipherBytes, 0, cipherLength);

        var key = DeriveKey(keyMaterial, salt, KeySizeBytes);
        var plainBytes = new byte[cipherLength];

        try
        {
            using var aesGcm = new AesGcm(key, TagSizeBytes);
            aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    private static byte[] DeriveKey(byte[] keyMaterial, byte[] salt, int keyBytes)
    {
        return Rfc2898DeriveBytes.Pbkdf2(keyMaterial, salt, Iterations, HashAlgorithmName.SHA256, keyBytes);
    }
}

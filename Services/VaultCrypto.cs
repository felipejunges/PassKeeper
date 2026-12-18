using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using NSec.Cryptography;

namespace PassKeeper.Services;

/// <summary>
/// The vault file format:
/// <code>
/// header: magic(4) version(1) argonMemoryKiB(4) argonPasses(4) argonSalt(16) saveSalt(32)
/// body:   AES-256-GCM ciphertext, tag(16)
/// </code>
/// master key = Argon2id(master password, argonSalt).
/// file key and nonce = HKDF-SHA-512(master key, saveSalt), so every save uses a fresh pair.
/// The whole header is authenticated as associated data.
///
/// Post-quantum: every primitive is symmetric. Shor's algorithm does not apply, and Grover's leaves a
/// 256-bit key with about 128 bits of strength. A KEM such as ML-KEM exists to exchange keys with another
/// party; here its private key would have to be protected by this same password, so it would add no strength.
/// </summary>
public static class VaultCrypto
{
    private const byte Version = 1;
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int ArgonSaltSize = 16;
    private const int SaveSaltSize = 32;
    private const int ArgonSaltOffset = 13;
    private const int SaveSaltOffset = ArgonSaltOffset + ArgonSaltSize;
    private const int HeaderSize = SaveSaltOffset + SaveSaltSize;

    private static ReadOnlySpan<byte> Magic => "PWMV"u8;
    private static ReadOnlySpan<byte> HkdfInfo => "vault-file-key-and-nonce-v1"u8;

    /// <summary>Argon2id settings. Stored in the file, so the defaults can be raised later.</summary>
    public sealed record KdfParameters(int MemoryKiB, int Passes, byte[] Salt)
    {
        public static KdfParameters CreateDefault() =>
            new(256 * 1024, 4, RandomNumberGenerator.GetBytes(ArgonSaltSize));

        // Bounds keep a damaged or hostile file from exhausting memory or hanging the app.
        public bool IsAcceptable => MemoryKiB is >= 64 * 1024 and <= 2 * 1024 * 1024 && Passes is >= 1 and <= 20;
    }

    public static SensitiveBuffer DeriveMasterKey(string password, KdfParameters kdf)
    {
        // Normalized so that accented characters match however the keyboard composes them.
        var normalized = password.Normalize(NormalizationForm.FormKC);
        using var passwordBytes = new SensitiveBuffer(Encoding.UTF8.GetByteCount(normalized));
        Encoding.UTF8.GetBytes(normalized, passwordBytes.Span);

        var argon2 = new Argon2id(new Argon2Parameters
        {
            DegreeOfParallelism = 1, // the only value libsodium supports
            MemorySize = kdf.MemoryKiB,
            NumberOfPasses = kdf.Passes,
        });
        var masterKey = new SensitiveBuffer(KeySize);
        argon2.DeriveBytes(passwordBytes.Span, kdf.Salt, masterKey.Span);
        return masterKey;
    }

    public static KdfParameters ReadKdfParameters(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderSize + TagSize || !file.StartsWith(Magic))
            throw new VaultException("The vault file is damaged or is not a vault.");
        if (file[4] != Version)
            throw new VaultException("This vault was written by a newer version of the app.");

        var kdf = new KdfParameters(
            BinaryPrimitives.ReadInt32LittleEndian(file[5..]),
            BinaryPrimitives.ReadInt32LittleEndian(file[9..]),
            file.Slice(ArgonSaltOffset, ArgonSaltSize).ToArray());
        return kdf.IsAcceptable ? kdf : throw new VaultException("The vault file is damaged.");
    }

    public static byte[] Encrypt(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> masterKey, KdfParameters kdf)
    {
        var file = new byte[HeaderSize + plaintext.Length + TagSize];
        var header = file.AsSpan(0, HeaderSize);
        Magic.CopyTo(header);
        header[4] = Version;
        BinaryPrimitives.WriteInt32LittleEndian(header[5..], kdf.MemoryKiB);
        BinaryPrimitives.WriteInt32LittleEndian(header[9..], kdf.Passes);
        kdf.Salt.CopyTo(header[ArgonSaltOffset..]);
        RandomNumberGenerator.Fill(header[SaveSaltOffset..]);

        Span<byte> keyAndNonce = stackalloc byte[KeySize + NonceSize];
        try
        {
            HKDF.DeriveKey(HashAlgorithmName.SHA512, masterKey, keyAndNonce, header[SaveSaltOffset..], HkdfInfo);
            using var aes = new AesGcm(keyAndNonce[..KeySize], TagSize);
            aes.Encrypt(keyAndNonce[KeySize..], plaintext,
                file.AsSpan(HeaderSize, plaintext.Length), file.AsSpan(HeaderSize + plaintext.Length), header);
            return file;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyAndNonce);
        }
    }

    /// <exception cref="AuthenticationTagMismatchException">Wrong key, or the file was altered.</exception>
    public static SensitiveBuffer Decrypt(ReadOnlySpan<byte> file, ReadOnlySpan<byte> masterKey)
    {
        var header = file[..HeaderSize];
        var plaintext = new SensitiveBuffer(file.Length - HeaderSize - TagSize);

        Span<byte> keyAndNonce = stackalloc byte[KeySize + NonceSize];
        try
        {
            HKDF.DeriveKey(HashAlgorithmName.SHA512, masterKey, keyAndNonce, header[SaveSaltOffset..], HkdfInfo);
            using var aes = new AesGcm(keyAndNonce[..KeySize], TagSize);
            aes.Decrypt(keyAndNonce[KeySize..], file[HeaderSize..^TagSize], file[^TagSize..], plaintext.Span, header);
            return plaintext;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyAndNonce);
        }
    }
}

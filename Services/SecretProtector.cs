using System;
using System.Security.Cryptography;
using System.Text;
using PassKeeper.Models;
using NSec.Cryptography;

namespace PassKeeper.Services;

/// <summary>
/// Encrypts secrets in memory with a random key that is never stored. NSec keeps the key in libsodium's
/// guarded memory: locked against swapping, left out of core dumps and wiped on disposal. Disposing
/// therefore makes every secret unreadable, even where the garbage collector has not reclaimed it.
/// </summary>
public sealed class SecretProtector : IDisposable
{
    // Its 24-byte nonce is large enough to be picked at random.
    private static readonly AeadAlgorithm Algorithm = AeadAlgorithm.XChaCha20Poly1305;

    private readonly Key _key = Key.Create(Algorithm);

    public ProtectedSecret Protect(ReadOnlySpan<byte> secret)
    {
        if (secret.IsEmpty)
            return ProtectedSecret.Empty;

        var sealedBytes = new byte[Algorithm.NonceSize + secret.Length + Algorithm.TagSize];
        var nonce = sealedBytes.AsSpan(0, Algorithm.NonceSize);
        RandomNumberGenerator.Fill(nonce);
        Algorithm.Encrypt(_key, nonce, [], secret, sealedBytes.AsSpan(Algorithm.NonceSize));
        return new ProtectedSecret(sealedBytes);
    }

    public ProtectedSecret Protect(string secret)
    {
        using var bytes = new SensitiveBuffer(Encoding.UTF8.GetByteCount(secret));
        Encoding.UTF8.GetBytes(secret, bytes.Span);
        return Protect(bytes.Span);
    }

    /// <summary>Decrypts into a buffer that the caller must dispose.</summary>
    public SensitiveBuffer Reveal(ProtectedSecret secret)
    {
        if (secret.IsEmpty)
            return new SensitiveBuffer(0);

        var nonce = secret.SealedBytes[..Algorithm.NonceSize];
        var ciphertext = secret.SealedBytes[Algorithm.NonceSize..];
        var plaintext = new SensitiveBuffer(ciphertext.Length - Algorithm.TagSize);
        if (Algorithm.Decrypt(_key, nonce, [], ciphertext, plaintext.Span))
            return plaintext;
        plaintext.Dispose();
        throw new CryptographicException("The secret belongs to another vault session.");
    }

    /// <summary>Decrypts into a string, which cannot be wiped. Only for a value the user asked for.</summary>
    public string RevealText(ProtectedSecret secret)
    {
        using var bytes = Reveal(secret);
        return Encoding.UTF8.GetString(bytes.Span);
    }

    public void Dispose() => _key.Dispose();
}

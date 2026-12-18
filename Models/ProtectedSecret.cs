using System;

namespace PassKeeper.Models;

/// <summary>A value kept encrypted in memory. Only the vault it came from can reveal it, until that is locked.</summary>
public sealed class ProtectedSecret(byte[] sealedBytes)
{
    public static readonly ProtectedSecret Empty = new([]);

    public bool IsEmpty => sealedBytes.Length == 0;

    /// <summary>Nonce and ciphertext.</summary>
    public ReadOnlySpan<byte> SealedBytes => sealedBytes;
}

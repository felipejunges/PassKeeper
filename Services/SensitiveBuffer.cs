using System;
using System.Buffers;
using System.Security.Cryptography;

namespace PassKeeper.Services;

/// <summary>
/// Bytes that are wiped on disposal. They are pinned, because the garbage collector leaves copies behind
/// when it moves an array.
/// </summary>
public sealed class SensitiveBuffer(int length) : IBufferWriter<byte>, IDisposable
{
    private byte[] _bytes = GC.AllocateArray<byte>(length, pinned: true);
    private int _written;

    /// <summary>The whole buffer.</summary>
    public Span<byte> Span => _bytes;

    /// <summary>Fills up the written part to a multiple of <paramref name="block"/> and returns it.</summary>
    public ReadOnlySpan<byte> PadWritten(int block, byte value)
    {
        var padding = block - _written % block;
        GetSpan(padding)[..padding].Fill(value);
        Advance(padding);
        return _bytes.AsSpan(0, _written);
    }

    public void Advance(int count) => _written += count;

    public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        var needed = _written + Math.Max(sizeHint, 1);
        if (needed > _bytes.Length)
        {
            var larger = GC.AllocateArray<byte>(Math.Max(needed, _bytes.Length * 2), pinned: true);
            _bytes.AsSpan(0, _written).CopyTo(larger);
            CryptographicOperations.ZeroMemory(_bytes);
            _bytes = larger;
        }
        return _bytes.AsMemory(_written);
    }

    public void Dispose() => CryptographicOperations.ZeroMemory(_bytes);
}

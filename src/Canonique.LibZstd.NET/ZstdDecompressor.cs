// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>
/// Decompresses one input after another, reusing its memory. It serves one thread at a time: a call while another runs
/// is an <see cref="InvalidOperationException"/>, so give each thread its own.
/// </summary>
public sealed unsafe class ZstdDecompressor : IDisposable
{
    /// <summary>
    /// The size up to which <see cref="Decompress(ReadOnlySpan{byte}, int)"/> trusts the size a frame says and allocates
    /// it at once; above it the output grows as it is produced, so a small forged frame cannot claim gigabytes.
    /// </summary>
    private const int TrustedContentSize = 16 * 1024 * 1024;

    private readonly DecompressionHandle _handle;
    private readonly bool _hasDictionary;

    /// <summary>Creates a decompressor.</summary>
    public ZstdDecompressor()
        : this(new ZstdDecompressionOptions())
    {
    }

    /// <summary>Creates a decompressor for frames compressed with a dictionary.</summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <exception cref="ObjectDisposedException">The dictionary is disposed.</exception>
    /// <exception cref="ZstdException">The dictionary is corrupted.</exception>
    public ZstdDecompressor(ZstdDictionary dictionary)
        : this(new ZstdDecompressionOptions { Dictionary = dictionary ?? throw new ArgumentNullException(nameof(dictionary)) })
    {
    }

    /// <summary>Creates a decompressor with options.</summary>
    /// <param name="options">How to decompress.</param>
    /// <exception cref="ObjectDisposedException">The dictionary is disposed.</exception>
    /// <exception cref="ZstdException">The dictionary is corrupted.</exception>
    public ZstdDecompressor(ZstdDecompressionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _handle = Configure(options);
        _hasDictionary = options.Dictionary is not null;
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="maxLength">The most bytes to produce.</param>
    /// <returns>The data.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or holds more than <paramref name="maxLength"/> bytes.</exception>
    public byte[] Decompress(ReadOnlySpan<byte> source, int maxLength = int.MaxValue)
    {
        using var lease = _handle.Enter(this);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        return DecompressToArray(source, maxLength);
    }

    // What Decompress returns, with the context held by the caller.
    private byte[] DecompressToArray(ReadOnlySpan<byte> source, int maxLength)
    {
        ulong declared;
        nuint first;
        fixed (byte* src = source)
        {
            declared = Lib.ZSTD_getFrameContentSize(src, (nuint)source.Length);
            first = Lib.ZSTD_findFrameCompressedSize(src, (nuint)source.Length);
        }

        if (declared == Lib.ZSTD_CONTENTSIZE_ERROR)
        {
            // Says whether the input is not zstd or only cut short.
            Zstd.ReadFrameHeader(source);
            throw new ZstdException(ZstdErrorCode.PrefixUnknown, "The input is not zstd data.");
        }

        if (declared != Lib.ZSTD_CONTENTSIZE_UNKNOWN)
        {
            if (declared > (ulong)maxLength)
            {
                throw TooLong(maxLength);
            }

            // One frame that says a size small enough to trust: decompressed in one call into exactly that.
            if (first == (nuint)source.Length && declared <= TrustedContentSize)
            {
                var exact = new byte[(int)declared];
                var written = DecompressAtOnce(source, exact);
                return written == exact.Length ? exact : exact.AsSpan(0, written).ToArray();
            }
        }

        return DecompressGrowing(source, maxLength);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="maxLength">The most bytes to produce.</param>
    /// <returns>The data.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or holds more than <paramref name="maxLength"/> bytes.</exception>
    public byte[] Decompress(byte[] source, int maxLength = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Decompress(source.AsSpan(), maxLength);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/> into <paramref name="destination"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or <paramref name="destination"/> is too small.</exception>
    public int Decompress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        using var lease = _handle.Enter(this);

        // libzstd takes no input for no frames; here it is data cut before its first byte.
        if (source.IsEmpty)
        {
            throw Native.Truncated();
        }

        return DecompressAtOnce(source, destination);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/> into <paramref name="destination"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or <paramref name="destination"/> is too small.</exception>
    public int Decompress(byte[] source, byte[] destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return Decompress(source.AsSpan(), destination.AsSpan());
    }

    /// <summary>
    /// Decompresses a frame that <see cref="ZstdCompressor.CompressWithPrefix(byte[], byte[])"/> made: one that refers
    /// back to <paramref name="prefix"/>.
    /// </summary>
    /// <remarks>
    /// The prefix has to be the one compressed with. With another one the result is an error or wrong data, which only
    /// <see cref="ZstdCompressionOptions.Checksum"/> surely tells. A frame whose window is above
    /// <see cref="ZstdDecompressionOptions.MaxWindowLog"/> may need that option, as with any frame.
    /// </remarks>
    /// <param name="source">One whole frame.</param>
    /// <param name="prefix">The prefix the frame was compressed with.</param>
    /// <param name="maxLength">The most bytes to produce.</param>
    /// <returns>The data.</returns>
    /// <exception cref="ZstdException">The input is not one whole zstd frame, or holds more than <paramref name="maxLength"/> bytes.</exception>
    /// <exception cref="InvalidOperationException">The decompressor has a dictionary, or is in use on another thread.</exception>
    /// <exception cref="ObjectDisposedException">The decompressor is disposed.</exception>
    public byte[] DecompressWithPrefix(ReadOnlySpan<byte> source, ReadOnlySpan<byte> prefix, int maxLength = int.MaxValue)
    {
        using var lease = _handle.Enter(this);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        CheckForPrefix(source);
        fixed (byte* bytes = prefix)
        {
            try
            {
                // A failed call may have left the context inside a frame, where nothing can be referred to.
                Native.Check(Lib.ZSTD_DCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));
                Native.Check(Lib.ZSTD_DCtx_refPrefix(_handle.Pointer, bytes, (nuint)prefix.Length));
                return DecompressToArray(source, maxLength);
            }
            finally
            {
                DropPrefix();
            }
        }
    }

    /// <inheritdoc cref="DecompressWithPrefix(ReadOnlySpan{byte}, ReadOnlySpan{byte}, int)"/>
    public byte[] DecompressWithPrefix(byte[] source, byte[] prefix, int maxLength = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(prefix);
        return DecompressWithPrefix(source.AsSpan(), prefix.AsSpan(), maxLength);
    }

    /// <inheritdoc cref="DecompressWithPrefix(ReadOnlySpan{byte}, ReadOnlySpan{byte}, int)"/>
    /// <param name="source">One whole frame.</param>
    /// <param name="prefix">The prefix the frame was compressed with.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    /// <exception cref="ArgumentException"><paramref name="destination"/> overlaps <paramref name="prefix"/>.</exception>
    /// <exception cref="ZstdException">The input is not one whole zstd frame, or <paramref name="destination"/> is too small.</exception>
    public int DecompressWithPrefix(ReadOnlySpan<byte> source, ReadOnlySpan<byte> prefix, Span<byte> destination)
    {
        Native.CheckApart(prefix, destination);
        using var lease = _handle.Enter(this);
        CheckForPrefix(source);
        fixed (byte* bytes = prefix)
        {
            try
            {
                // A failed call may have left the context inside a frame, where nothing can be referred to.
                Native.Check(Lib.ZSTD_DCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));
                Native.Check(Lib.ZSTD_DCtx_refPrefix(_handle.Pointer, bytes, (nuint)prefix.Length));
                return DecompressAtOnce(source, destination);
            }
            finally
            {
                DropPrefix();
            }
        }
    }

    /// <inheritdoc cref="DecompressWithPrefix(ReadOnlySpan{byte}, ReadOnlySpan{byte}, Span{byte})"/>
    public int DecompressWithPrefix(byte[] source, byte[] prefix, byte[] destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(destination);
        return DecompressWithPrefix(source.AsSpan(), prefix.AsSpan(), destination.AsSpan());
    }

    /// <summary>
    /// The memory libzstd holds for this decompressor now, in bytes; a dictionary shared with others is not counted
    /// (<see cref="ZstdDictionary.GetMemoryUsage"/>).
    /// </summary>
    /// <returns>The bytes.</returns>
    /// <exception cref="InvalidOperationException">The decompressor is in use on another thread.</exception>
    /// <exception cref="ObjectDisposedException">The decompressor is disposed.</exception>
    public long GetMemoryUsage()
    {
        using var lease = _handle.Enter(this);
        return (long)Lib.ZSTD_sizeof_DCtx(_handle.Pointer);
    }

    /// <summary>Frees the decompressor's memory.</summary>
    public void Dispose() => _handle.Dispose();

    /// <summary>A context with the largest window and the dictionary set.</summary>
    internal static DecompressionHandle Configure(ZstdDecompressionOptions options)
    {
        var handle = new DecompressionHandle();
        try
        {
            if (options.MaxWindowLog != 0)
            {
                Native.Check(Lib.ZSTD_DCtx_setParameter(handle.Pointer, ZSTD_dParameter.ZSTD_d_windowLogMax, options.MaxWindowLog));
            }

            if (options.Dictionary is not null)
            {
                handle.Use(options.Dictionary);
            }

            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static ZstdException TooLong(int maxLength)
        => new(ZstdErrorCode.DestinationSizeTooSmall, $"The data is longer than {maxLength} bytes.");

    // libzstd refers to a prefix for one frame: of several, one call decompresses all with it and a stream only the
    // first, so a second frame is refused.
    private void CheckForPrefix(ReadOnlySpan<byte> source)
    {
        if (_hasDictionary)
        {
            throw new InvalidOperationException("A frame refers to a dictionary or to a prefix, and this decompressor has a dictionary.");
        }

        if (Zstd.GetFrameCompressedLength(source) != source.Length)
        {
            throw new ZstdException(ZstdErrorCode.SourceSizeWrong, "The input holds more than one frame, and a prefix serves one.");
        }
    }

    // While the prefix is still pinned: libzstd is left referring to nothing.
    private void DropPrefix()
    {
        Native.Check(Lib.ZSTD_DCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));
        Native.Check(Lib.ZSTD_DCtx_refPrefix(_handle.Pointer, null, 0));
    }

    // Every frame in one call, with the context held by the caller.
    private int DecompressAtOnce(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        fixed (byte* src = source)
        fixed (byte* dst = destination)
        {
            return (int)Native.Check(Lib.ZSTD_decompressDCtx(_handle.Pointer, dst, (nuint)destination.Length, src, (nuint)source.Length));
        }
    }

    // Streams the frames into a buffer that doubles as it fills, up to maxLength.
    private byte[] DecompressGrowing(ReadOnlySpan<byte> source, int maxLength)
    {
        Native.Check(Lib.ZSTD_DCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));

        // Room for one byte more than allowed: data that is too long shows itself by filling it, while data of exactly
        // maxLength bytes still has room for libzstd to read the end of its frame.
        var capacity = (int)Math.Min((long)maxLength + 1, Array.MaxLength);
        var output = new byte[Math.Clamp((long)source.Length * 4, Math.Min(4096, capacity), capacity)];
        nuint length = 0;
        nuint last = 0;
        fixed (byte* src = source)
        {
            var input = new ZSTD_inBuffer { src = src, size = (nuint)source.Length };
            while (input.pos < input.size || last != 0)
            {
                if (length == (nuint)output.Length)
                {
                    if (output.Length == capacity)
                    {
                        throw TooLong(maxLength);
                    }

                    Array.Resize(ref output, (int)Math.Min((long)output.Length * 2, capacity));
                }

                fixed (byte* dst = output)
                {
                    var buffer = new ZSTD_outBuffer { dst = dst, size = (nuint)output.Length, pos = length };
                    var before = input.pos;
                    last = Native.Check(Lib.ZSTD_decompressStream((ZSTD_DStream*)_handle.Pointer, &buffer, &input));
                    length = buffer.pos;
                    if (length > (nuint)maxLength)
                    {
                        throw TooLong(maxLength);
                    }

                    if (input.pos == input.size && last != 0 && buffer.pos < buffer.size && before == input.pos)
                    {
                        throw Native.Truncated();
                    }
                }
            }
        }

        return (int)length == output.Length ? output : output.AsSpan(0, (int)length).ToArray();
    }
}

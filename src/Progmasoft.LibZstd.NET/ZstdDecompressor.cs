// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Diagnostics.CodeAnalysis;
using Progmasoft.InvokeLibZstd;
using Lib = Progmasoft.InvokeLibZstd.LibZstd;

namespace Progmasoft.LibZstd;

/// <summary>
/// Decompresses one input after another, reusing its memory. Not for two threads at once; give each thread its own.
/// </summary>
public sealed unsafe class ZstdDecompressor : IDisposable
{
    /// <summary>
    /// The size up to which <see cref="Decompress(ReadOnlySpan{byte}, int)"/> trusts the size a frame says and allocates
    /// it at once; above it the output grows as it is produced, so a small forged frame cannot claim gigabytes.
    /// </summary>
    private const int TrustedContentSize = 16 * 1024 * 1024;

    private readonly DecompressionHandle _handle;

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Borrowed handle reference-counted via DangerousAddRef and DangerousRelease, owned by ZstdDictionary.")]
    private readonly DecompressionDictionaryHandle? _dictionary;
    private bool _dictionaryRef;

    /// <summary>Creates a decompressor.</summary>
    /// <param name="dictionary">The dictionary the frames were compressed with, if any.</param>
    /// <param name="maxWindowLog">The binary logarithm of the largest window a frame may need; 0 for libzstd's default (27, 128 MiB).</param>
    public ZstdDecompressor(ZstdDictionary? dictionary = null, int maxWindowLog = 0)
    {
        _handle = Configure(maxWindowLog);
        if (dictionary is not null)
        {
            _dictionary = Attach(_handle, dictionary, ref _dictionaryRef);
        }
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="maxLength">The most bytes to produce.</param>
    /// <returns>The data.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or holds more than <paramref name="maxLength"/> bytes.</exception>
    public byte[] Decompress(ReadOnlySpan<byte> source, int maxLength = int.MaxValue)
    {
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        ulong declared;
        nuint first;
        fixed (byte* src = source)
        {
            declared = Lib.ZSTD_getFrameContentSize(src, (nuint)source.Length);
            first = Lib.ZSTD_findFrameCompressedSize(src, (nuint)source.Length);
        }

        if (declared == Lib.ZSTD_CONTENTSIZE_ERROR)
        {
            throw new ZstdException(ZstdErrorCode.PrefixUnknown, "The input is not zstd data.");
        }

        // One frame that says a size small enough to trust: decompressed in one call into exactly that.
        if (declared != Lib.ZSTD_CONTENTSIZE_UNKNOWN && first == (nuint)source.Length && declared <= TrustedContentSize)
        {
            if (declared > (ulong)maxLength)
            {
                throw TooLong(maxLength);
            }

            var exact = new byte[(int)declared];
            var written = Decompress(source, exact);
            return written == exact.Length ? exact : exact.AsSpan(0, written).ToArray();
        }

        return DecompressGrowing(source, maxLength);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <returns>The data.</returns>
    public byte[] Decompress(byte[] source)
        => Decompress(new ReadOnlySpan<byte>(source ?? throw new ArgumentNullException(nameof(source))));

    /// <summary>Decompresses every frame of <paramref name="source"/> into <paramref name="destination"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or <paramref name="destination"/> is too small.</exception>
    public int Decompress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        fixed (byte* src = source)
        fixed (byte* dst = destination)
        {
            return (int)Native.Check(Lib.ZSTD_decompressDCtx(_handle.Pointer, dst, (nuint)destination.Length, src, (nuint)source.Length));
        }
    }

    /// <summary>Frees the decompressor's memory.</summary>
    public void Dispose()
    {
        _handle.Dispose();
        if (_dictionaryRef)
        {
            _dictionaryRef = false;
            _dictionary!.DangerousRelease();
        }
    }

    /// <summary>A context with the largest window set.</summary>
    internal static DecompressionHandle Configure(int maxWindowLog)
    {
        var handle = new DecompressionHandle();
        try
        {
            if (maxWindowLog != 0)
            {
                var bounds = Lib.ZSTD_dParam_getBounds(ZSTD_dParameter.ZSTD_d_windowLogMax);
                if (maxWindowLog < bounds.lowerBound || maxWindowLog > bounds.upperBound)
                {
                    throw new ArgumentOutOfRangeException(nameof(maxWindowLog), maxWindowLog,
                        $"maxWindowLog must be 0 or from {bounds.lowerBound} to {bounds.upperBound}.");
                }

                Native.Check(Lib.ZSTD_DCtx_setParameter(handle.Pointer, ZSTD_dParameter.ZSTD_d_windowLogMax, maxWindowLog));
            }

            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Makes the context use the dictionary and keeps the dictionary alive until released.</summary>
    internal static DecompressionDictionaryHandle Attach(DecompressionHandle handle, ZstdDictionary dictionary, ref bool added)
    {
        var digested = dictionary.DecompressionHandle;
        digested.DangerousAddRef(ref added);
        Native.Check(Lib.ZSTD_DCtx_refDDict(handle.Pointer, digested.Pointer));
        return digested;
    }

    private static ZstdException TooLong(int maxLength)
        => new(ZstdErrorCode.DestinationSizeTooSmall, $"The data is longer than {maxLength} bytes.");

    // Streams the frames into a buffer that doubles as it fills, up to maxLength.
    private byte[] DecompressGrowing(ReadOnlySpan<byte> source, int maxLength)
    {
        Native.Check(Lib.ZSTD_DCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));
        var output = new byte[Math.Min(Math.Max(source.Length * 4, 4096), Math.Max(maxLength, 1))];
        nuint length = 0;
        nuint last = 0;
        fixed (byte* src = source)
        {
            var input = new ZSTD_inBuffer { src = src, size = (nuint)source.Length };
            while (input.pos < input.size || last != 0)
            {
                if (length == (nuint)output.Length)
                {
                    if (output.Length >= maxLength)
                    {
                        throw TooLong(maxLength);
                    }

                    Array.Resize(ref output, (int)Math.Min((long)output.Length * 2, maxLength));
                }

                fixed (byte* dst = output)
                {
                    var buffer = new ZSTD_outBuffer { dst = dst, size = (nuint)output.Length, pos = length };
                    var before = input.pos;
                    last = Native.Check(Lib.ZSTD_decompressStream((ZSTD_DStream*)_handle.Pointer, &buffer, &input));
                    length = buffer.pos;
                    if (input.pos == input.size && last != 0 && buffer.pos < buffer.size && before == input.pos)
                    {
                        throw Native.Truncated();
                    }
                }
            }
        }

        return output.AsSpan(0, (int)length).ToArray();
    }
}

// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>
/// Compresses one input after another with the same options, reusing its memory. It serves one thread at a time: a call
/// while another runs is an <see cref="InvalidOperationException"/>, so give each thread its own.
/// </summary>
public sealed unsafe class ZstdCompressor : IDisposable
{
    private readonly CompressionHandle _handle;

    /// <summary>Creates a compressor at a level.</summary>
    /// <param name="level">The compression level.</param>
    /// <exception cref="ArgumentOutOfRangeException">The level is outside what libzstd allows.</exception>
    public ZstdCompressor(int level = Zstd.DefaultLevel)
    {
        Zstd.CheckLevel(level, nameof(level));
        _handle = Configure(new ZstdCompressionOptions { Level = level });
    }

    /// <summary>Creates a compressor with options.</summary>
    /// <param name="options">How to compress.</param>
    /// <exception cref="ObjectDisposedException">The dictionary is disposed.</exception>
    /// <exception cref="ZstdException">The dictionary is corrupted, or the options cannot be used together.</exception>
    public ZstdCompressor(ZstdCompressionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _handle = Configure(options);
    }

    /// <summary>Compresses <paramref name="source"/> into one frame.</summary>
    /// <param name="source">The data.</param>
    /// <returns>The frame.</returns>
    public byte[] Compress(ReadOnlySpan<byte> source)
    {
        var destination = new byte[Zstd.GetMaxCompressedLength(source.Length)];
        var written = Compress(source, destination.AsSpan());
        return destination.AsSpan(0, written).ToArray();
    }

    /// <summary>Compresses <paramref name="source"/> into one frame.</summary>
    /// <param name="source">The data.</param>
    /// <returns>The frame.</returns>
    public byte[] Compress(byte[] source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Compress(source.AsSpan());
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame; <see cref="Zstd.GetMaxCompressedLength"/> is always enough.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ZstdException"><paramref name="destination"/> is too small.</exception>
    public int Compress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        using var lease = _handle.Enter(this);
        return (int)Native.Check(Compress2(source, destination));
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame; <see cref="Zstd.GetMaxCompressedLength"/> is always enough.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ZstdException"><paramref name="destination"/> is too small.</exception>
    public int Compress(byte[] source, byte[] destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return Compress(source.AsSpan(), destination.AsSpan());
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame.</param>
    /// <param name="written">The frame's length, or 0.</param>
    /// <returns>Whether <paramref name="destination"/> was large enough.</returns>
    public bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int written)
    {
        using var lease = _handle.Enter(this);
        var result = Compress2(source, destination);
        if (Lib.ZSTD_isError(result) != 0)
        {
            if (Lib.ZSTD_getErrorCode(result) == ZSTD_ErrorCode.ZSTD_error_dstSize_tooSmall)
            {
                written = 0;
                return false;
            }

            throw Native.Error(result);
        }

        written = (int)result;
        return true;
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame.</param>
    /// <param name="written">The frame's length, or 0.</param>
    /// <returns>Whether <paramref name="destination"/> was large enough.</returns>
    public bool TryCompress(byte[] source, byte[] destination, out int written)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return TryCompress(source.AsSpan(), destination.AsSpan(), out written);
    }

    /// <summary>Frees the compressor's memory.</summary>
    public void Dispose() => _handle.Dispose();

    /// <summary>A context with the options and the dictionary set.</summary>
    internal static CompressionHandle Configure(ZstdCompressionOptions options)
    {
        var handle = new CompressionHandle();
        try
        {
            Set(handle, ZSTD_cParameter.ZSTD_c_compressionLevel, options.Level);
            Set(handle, ZSTD_cParameter.ZSTD_c_checksumFlag, options.Checksum ? 1 : 0);
            if (options.Workers > 0)
            {
                Set(handle, ZSTD_cParameter.ZSTD_c_nbWorkers, options.Workers);
            }

            if (options.WindowLog != 0)
            {
                Set(handle, ZSTD_cParameter.ZSTD_c_windowLog, options.WindowLog);
            }

            if (options.LongDistanceMatching)
            {
                Set(handle, ZSTD_cParameter.ZSTD_c_enableLongDistanceMatching, 1);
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

    private static void Set(CompressionHandle handle, ZSTD_cParameter parameter, int value)
        => Native.Check(Lib.ZSTD_CCtx_setParameter(handle.Pointer, parameter, value));

    // One frame, with the context held by the caller.
    private nuint Compress2(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        fixed (byte* src = source)
        fixed (byte* dst = destination)
        {
            return Lib.ZSTD_compress2(_handle.Pointer, dst, (nuint)destination.Length, src, (nuint)source.Length);
        }
    }
}

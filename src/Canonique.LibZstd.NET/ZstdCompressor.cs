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
    private readonly bool _hasDictionary;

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
        _hasDictionary = options.Dictionary is not null;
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

    /// <summary>
    /// Compresses <paramref name="source"/> into one frame that may refer back to <paramref name="prefix"/>, so one
    /// version of data compresses into little more than what changed since another. Only a decompression given the same
    /// prefix reads the frame: <see cref="ZstdDecompressor.DecompressWithPrefix(byte[], byte[], int)"/>.
    /// </summary>
    /// <remarks>
    /// A match reaches back no further than the window, so of a prefix longer than that only its end, or nothing, is
    /// used: set <see cref="ZstdCompressionOptions.WindowLog"/> so that the window holds the prefix and the data, and
    /// for large ones <see cref="ZstdCompressionOptions.LongDistanceMatching"/> too. The prefix is used for this frame
    /// alone, and libzstd reads it anew each time.
    /// </remarks>
    /// <param name="source">The data.</param>
    /// <param name="prefix">The data the frame may refer to, such as the earlier version; empty for none.</param>
    /// <returns>The frame.</returns>
    /// <exception cref="InvalidOperationException">The compressor has a dictionary, or is in use on another thread.</exception>
    /// <exception cref="ObjectDisposedException">The compressor is disposed.</exception>
    public byte[] CompressWithPrefix(ReadOnlySpan<byte> source, ReadOnlySpan<byte> prefix)
    {
        var destination = new byte[Zstd.GetMaxCompressedLength(source.Length)];
        var written = CompressWithPrefix(source, prefix, destination.AsSpan());
        return destination.AsSpan(0, written).ToArray();
    }

    /// <inheritdoc cref="CompressWithPrefix(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public byte[] CompressWithPrefix(byte[] source, byte[] prefix)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(prefix);
        return CompressWithPrefix(source.AsSpan(), prefix.AsSpan());
    }

    /// <inheritdoc cref="CompressWithPrefix(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    /// <param name="source">The data.</param>
    /// <param name="prefix">The data the frame may refer to, such as the earlier version; empty for none.</param>
    /// <param name="destination">Where to write the frame; <see cref="Zstd.GetMaxCompressedLength"/> is always enough.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ArgumentException"><paramref name="destination"/> overlaps <paramref name="prefix"/>.</exception>
    /// <exception cref="ZstdException"><paramref name="destination"/> is too small.</exception>
    public int CompressWithPrefix(ReadOnlySpan<byte> source, ReadOnlySpan<byte> prefix, Span<byte> destination)
    {
        Native.CheckApart(prefix, destination);
        using var lease = _handle.Enter(this);
        if (_hasDictionary)
        {
            throw new InvalidOperationException("A frame refers to a dictionary or to a prefix, and this compressor has a dictionary.");
        }

        fixed (byte* bytes = prefix)
        {
            try
            {
                // A failed call may have left the context inside its frame, where nothing can be referred to.
                Native.Check(Lib.ZSTD_CCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));
                Native.Check(Lib.ZSTD_CCtx_refPrefix(_handle.Pointer, bytes, (nuint)prefix.Length));
                return (int)Native.Check(Compress2(source, destination));
            }
            finally
            {
                // While the prefix is still pinned: the reset waits for workers that may read it after a failure.
                Native.Check(Lib.ZSTD_CCtx_reset(_handle.Pointer, ZSTD_ResetDirective.ZSTD_reset_session_only));
                Native.Check(Lib.ZSTD_CCtx_refPrefix(_handle.Pointer, null, 0));
            }
        }
    }

    /// <inheritdoc cref="CompressWithPrefix(ReadOnlySpan{byte}, ReadOnlySpan{byte}, Span{byte})"/>
    public int CompressWithPrefix(byte[] source, byte[] prefix, byte[] destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(destination);
        return CompressWithPrefix(source.AsSpan(), prefix.AsSpan(), destination.AsSpan());
    }

    /// <summary>
    /// The memory libzstd holds for this compressor now, in bytes. It grows with the level, the window and the workers; a
    /// dictionary shared with others is not counted (<see cref="ZstdDictionary.GetMemoryUsage"/>).
    /// </summary>
    /// <returns>The bytes.</returns>
    /// <exception cref="InvalidOperationException">The compressor is in use on another thread.</exception>
    /// <exception cref="ObjectDisposedException">The compressor is disposed.</exception>
    public long GetMemoryUsage()
    {
        using var lease = _handle.Enter(this);
        return (long)Lib.ZSTD_sizeof_CCtx(_handle.Pointer);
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
            Set(handle, ZSTD_cParameter.ZSTD_c_contentSizeFlag, options.WriteContentSize ? 1 : 0);
            Set(handle, ZSTD_cParameter.ZSTD_c_dictIDFlag, options.WriteDictionaryId ? 1 : 0);
            SetGiven(handle, options);
            if (options.Dictionary is not null)
            {
                if (options.SetsMatchSearch)
                {
                    handle.Load(options.Dictionary);
                }
                else
                {
                    handle.Use(options.Dictionary);
                }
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

    // The options whose 0 leaves the choice to libzstd, which is where a new context already is.
    private static void SetGiven(CompressionHandle handle, ZstdCompressionOptions options)
    {
        ReadOnlySpan<(ZSTD_cParameter Parameter, int Value)> given =
        [
            (ZSTD_cParameter.ZSTD_c_nbWorkers, options.Workers),
            (ZSTD_cParameter.ZSTD_c_windowLog, options.WindowLog),
            (ZSTD_cParameter.ZSTD_c_hashLog, options.HashLog),
            (ZSTD_cParameter.ZSTD_c_chainLog, options.ChainLog),
            (ZSTD_cParameter.ZSTD_c_searchLog, options.SearchLog),
            (ZSTD_cParameter.ZSTD_c_minMatch, options.MinMatchLength),
            (ZSTD_cParameter.ZSTD_c_targetLength, options.TargetLength),
            (ZSTD_cParameter.ZSTD_c_strategy, (int)options.Strategy),
            (ZSTD_cParameter.ZSTD_c_targetCBlockSize, options.TargetCompressedBlockSize),
            (ZSTD_cParameter.ZSTD_c_enableLongDistanceMatching, options.LongDistanceMatching ? 1 : 0),
            (ZSTD_cParameter.ZSTD_c_ldmHashLog, options.LongDistanceHashLog),
            (ZSTD_cParameter.ZSTD_c_ldmMinMatch, options.LongDistanceMinMatchLength),
            (ZSTD_cParameter.ZSTD_c_ldmBucketSizeLog, options.LongDistanceBucketSizeLog),
            (ZSTD_cParameter.ZSTD_c_ldmHashRateLog, options.LongDistanceHashRateLog),
            (ZSTD_cParameter.ZSTD_c_jobSize, options.JobSize),
            (ZSTD_cParameter.ZSTD_c_overlapLog, options.OverlapLog),
        ];
        foreach (var (parameter, value) in given)
        {
            if (value != 0)
            {
                Set(handle, parameter, value);
            }
        }
    }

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

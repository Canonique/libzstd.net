// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Diagnostics.CodeAnalysis;
using Progmasoft.InvokeLibZstd;
using Lib = Progmasoft.InvokeLibZstd.LibZstd;

namespace Progmasoft.LibZstd;

/// <summary>
/// Compresses one input after another with the same options, reusing its memory. Not for two threads at once; give
/// each thread its own.
/// </summary>
public sealed unsafe class ZstdCompressor : IDisposable
{
    private readonly CompressionHandle _handle;

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Borrowed handle reference-counted via DangerousAddRef and DangerousRelease, owned by ZstdDictionary.")]
    private readonly CompressionDictionaryHandle? _dictionary;
    private bool _dictionaryRef;

    /// <summary>Creates a compressor at a level.</summary>
    /// <param name="level">The compression level.</param>
    public ZstdCompressor(int level = Zstd.DefaultLevel)
        : this(new ZstdCompressionOptions { Level = level })
    {
    }

    /// <summary>Creates a compressor with options.</summary>
    /// <param name="options">How to compress.</param>
    public ZstdCompressor(ZstdCompressionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _handle = Configure(options);
        if (options.Dictionary is not null)
        {
            _dictionary = Attach(_handle, options.Dictionary, ref _dictionaryRef);
        }
    }

    /// <summary>Compresses <paramref name="source"/> into one frame.</summary>
    /// <param name="source">The data.</param>
    /// <returns>The frame.</returns>
    public byte[] Compress(ReadOnlySpan<byte> source)
    {
        var destination = new byte[Zstd.GetMaxCompressedLength(source.Length)];
        var written = Compress(source, destination);
        return destination.AsSpan(0, written).ToArray();
    }

    /// <summary>Compresses <paramref name="source"/> into one frame.</summary>
    /// <param name="source">The data.</param>
    /// <returns>The frame.</returns>
    public byte[] Compress(byte[] source)
        => Compress(new ReadOnlySpan<byte>(source ?? throw new ArgumentNullException(nameof(source))));

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame; <see cref="Zstd.GetMaxCompressedLength"/> is always enough.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ZstdException"><paramref name="destination"/> is too small.</exception>
    public int Compress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        fixed (byte* src = source)
        fixed (byte* dst = destination)
        {
            return (int)Native.Check(Lib.ZSTD_compress2(_handle.Pointer, dst, (nuint)destination.Length, src, (nuint)source.Length));
        }
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame.</param>
    /// <param name="written">The frame's length, or 0.</param>
    /// <returns>Whether <paramref name="destination"/> was large enough.</returns>
    public bool TryCompress(ReadOnlySpan<byte> source, Span<byte> destination, out int written)
    {
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);
        nuint result;
        fixed (byte* src = source)
        fixed (byte* dst = destination)
        {
            result = Lib.ZSTD_compress2(_handle.Pointer, dst, (nuint)destination.Length, src, (nuint)source.Length);
        }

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

    /// <summary>Frees the compressor's memory.</summary>
    public void Dispose()
    {
        _handle.Dispose();
        if (_dictionaryRef)
        {
            _dictionaryRef = false;
            _dictionary!.DangerousRelease();
        }
    }

    /// <summary>A context with the options set, checked against libzstd's bounds.</summary>
    internal static CompressionHandle Configure(ZstdCompressionOptions options)
    {
        Zstd.CheckLevel(options.Level, nameof(options.Level));
        ArgumentOutOfRangeException.ThrowIfNegative(options.Workers, nameof(options));
        var handle = new CompressionHandle();
        try
        {
            Set(handle, ZSTD_cParameter.ZSTD_c_compressionLevel, options.Level, nameof(options.Level));
            Set(handle, ZSTD_cParameter.ZSTD_c_checksumFlag, options.Checksum ? 1 : 0, nameof(options.Checksum));
            if (options.Workers > 0)
            {
                Set(handle, ZSTD_cParameter.ZSTD_c_nbWorkers, options.Workers, nameof(options.Workers));
            }

            if (options.WindowLog != 0)
            {
                Set(handle, ZSTD_cParameter.ZSTD_c_windowLog, options.WindowLog, nameof(options.WindowLog));
            }

            if (options.LongDistanceMatching)
            {
                Set(handle, ZSTD_cParameter.ZSTD_c_enableLongDistanceMatching, 1, nameof(options.LongDistanceMatching));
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
    internal static CompressionDictionaryHandle Attach(CompressionHandle handle, ZstdDictionary dictionary, ref bool added)
    {
        var digested = dictionary.CompressionHandle;
        digested.DangerousAddRef(ref added);
        Native.Check(Lib.ZSTD_CCtx_refCDict(handle.Pointer, digested.Pointer));
        return digested;
    }

    private static void Set(CompressionHandle handle, ZSTD_cParameter parameter, int value, string name)
    {
        var bounds = Lib.ZSTD_cParam_getBounds(parameter);
        if (Lib.ZSTD_isError(bounds.error) == 0 && (value < bounds.lowerBound || value > bounds.upperBound))
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} must be from {bounds.lowerBound} to {bounds.upperBound}.");
        }

        Native.Check(Lib.ZSTD_CCtx_setParameter(handle.Pointer, parameter, value));
    }
}

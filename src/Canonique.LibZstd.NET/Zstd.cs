// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Runtime.InteropServices;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>One-shot compression and decompression, and what libzstd allows.</summary>
public static unsafe class Zstd
{
    /// <summary>The level used when none is given.</summary>
    public const int DefaultLevel = 3;

    /// <summary>The lowest level: negative levels trade ratio for speed.</summary>
    public static int MinLevel { get; } = Lib.ZSTD_minCLevel();

    /// <summary>The highest level.</summary>
    public static int MaxLevel { get; } = Lib.ZSTD_maxCLevel();

    /// <summary>The version of the libzstd in use, such as 1.6.0.</summary>
    public static Version LibraryVersion { get; } = Version.Parse(Marshal.PtrToStringUTF8((nint)Lib.ZSTD_versionString())!);

    /// <summary>The longest frame <paramref name="length"/> bytes can compress to.</summary>
    /// <param name="length">The length of the data.</param>
    /// <returns>The longest frame.</returns>
    public static int GetMaxCompressedLength(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var bound = Lib.ZSTD_compressBound((nuint)length);
        if (Lib.ZSTD_isError(bound) != 0 || bound > (nuint)Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "The data is too long to compress into one array.");
        }

        return (int)bound;
    }

    /// <summary>Compresses <paramref name="source"/> into one frame.</summary>
    /// <param name="source">The data.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The frame.</returns>
    public static byte[] Compress(ReadOnlySpan<byte> source, int level = DefaultLevel)
    {
        using var compressor = new ZstdCompressor(level);
        return compressor.Compress(source);
    }

    /// <summary>Compresses <paramref name="source"/> into one frame.</summary>
    /// <param name="source">The data.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The frame.</returns>
    public static byte[] Compress(byte[] source, int level = DefaultLevel)
        => Compress(new ReadOnlySpan<byte>(source ?? throw new ArgumentNullException(nameof(source))), level);

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The frame's length.</returns>
    public static int Compress(ReadOnlySpan<byte> source, Span<byte> destination, int level = DefaultLevel)
    {
        using var compressor = new ZstdCompressor(level);
        return compressor.Compress(source, destination);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="maxLength">The most bytes to produce.</param>
    /// <returns>The data.</returns>
    public static byte[] Decompress(ReadOnlySpan<byte> source, int maxLength = int.MaxValue)
    {
        using var decompressor = new ZstdDecompressor();
        return decompressor.Decompress(source, maxLength);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <returns>The data.</returns>
    public static byte[] Decompress(byte[] source)
        => Decompress(new ReadOnlySpan<byte>(source ?? throw new ArgumentNullException(nameof(source))));

    /// <summary>Decompresses every frame of <paramref name="source"/> into <paramref name="destination"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    public static int Decompress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        using var decompressor = new ZstdDecompressor();
        return decompressor.Decompress(source, destination);
    }

    /// <summary>The content size the first frame says, or -1 when it does not say.</summary>
    /// <param name="source">The start of a frame.</param>
    /// <returns>The content size, or -1.</returns>
    /// <exception cref="ZstdException">The input does not start with a zstd frame header.</exception>
    public static long GetDecompressedLength(ReadOnlySpan<byte> source)
    {
        ulong size;
        fixed (byte* src = source)
        {
            size = Lib.ZSTD_getFrameContentSize(src, (nuint)source.Length);
        }

        return size switch
        {
            Lib.ZSTD_CONTENTSIZE_UNKNOWN => -1,
            Lib.ZSTD_CONTENTSIZE_ERROR => throw new ZstdException(ZstdErrorCode.PrefixUnknown, "The input is not zstd data."),
            > long.MaxValue => throw new ZstdException(ZstdErrorCode.FrameParameterUnsupported, "The frame says a size too large."),
            _ => (long)size,
        };
    }

    internal static void CheckLevel(int level, string name)
    {
        if (level < MinLevel || level > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(name, level, $"The level must be from {MinLevel} to {MaxLevel}.");
        }
    }
}

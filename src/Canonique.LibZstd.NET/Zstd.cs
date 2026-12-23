// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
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
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative, or the frame might not fit in an array.</exception>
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
    {
        ArgumentNullException.ThrowIfNull(source);
        return Compress(source.AsSpan(), level);
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame; <see cref="GetMaxCompressedLength"/> is always enough.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ZstdException"><paramref name="destination"/> is too small.</exception>
    public static int Compress(ReadOnlySpan<byte> source, Span<byte> destination, int level = DefaultLevel)
    {
        using var compressor = new ZstdCompressor(level);
        return compressor.Compress(source, destination);
    }

    /// <summary>Compresses <paramref name="source"/> into one frame in <paramref name="destination"/>.</summary>
    /// <param name="source">The data.</param>
    /// <param name="destination">Where to write the frame; <see cref="GetMaxCompressedLength"/> is always enough.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ZstdException"><paramref name="destination"/> is too small.</exception>
    public static int Compress(byte[] source, byte[] destination, int level = DefaultLevel)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return Compress(source.AsSpan(), destination.AsSpan(), level);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="maxLength">The most bytes to produce; set it for input from others, which can expand enormously.</param>
    /// <returns>The data.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or holds more than <paramref name="maxLength"/> bytes.</exception>
    public static byte[] Decompress(ReadOnlySpan<byte> source, int maxLength = int.MaxValue)
    {
        using var decompressor = new ZstdDecompressor();
        return decompressor.Decompress(source, maxLength);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="maxLength">The most bytes to produce; set it for input from others, which can expand enormously.</param>
    /// <returns>The data.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or holds more than <paramref name="maxLength"/> bytes.</exception>
    public static byte[] Decompress(byte[] source, int maxLength = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Decompress(source.AsSpan(), maxLength);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/> into <paramref name="destination"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or <paramref name="destination"/> is too small.</exception>
    public static int Decompress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        using var decompressor = new ZstdDecompressor();
        return decompressor.Decompress(source, destination);
    }

    /// <summary>Decompresses every frame of <paramref name="source"/> into <paramref name="destination"/>.</summary>
    /// <param name="source">One or more whole frames.</param>
    /// <param name="destination">Where to write the data.</param>
    /// <returns>The data's length.</returns>
    /// <exception cref="ZstdException">The input is not whole zstd data, or <paramref name="destination"/> is too small.</exception>
    public static int Decompress(byte[] source, byte[] destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return Decompress(source.AsSpan(), destination.AsSpan());
    }

    /// <summary>
    /// The content length the header of the first frame says, or -1 when it does not say, as frames of a stream do not
    /// unless it was told the length. It is the first frame's alone, not that of every frame <paramref name="source"/>
    /// holds; a skippable frame has no content. The number is what the input claims, not a checked fact.
    /// </summary>
    /// <param name="source">A frame, or at least its header.</param>
    /// <returns>The content length, or -1.</returns>
    /// <exception cref="ZstdException">The input does not start with a whole zstd frame header.</exception>
    public static long GetFrameContentLength(ReadOnlySpan<byte> source)
    {
        var header = ReadFrameHeader(source);
        if (header.frameType == ZSTD_FrameType_e.ZSTD_skippableFrame)
        {
            return 0;
        }

        return header.frameContentSize switch
        {
            Lib.ZSTD_CONTENTSIZE_UNKNOWN => -1,
            > long.MaxValue => throw new ZstdException(ZstdErrorCode.FrameParameterUnsupported, "The frame says a size too large."),
            var size => (long)size,
        };
    }

    /// <inheritdoc cref="GetFrameContentLength(ReadOnlySpan{byte})"/>
    public static long GetFrameContentLength(byte[] source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return GetFrameContentLength(source.AsSpan());
    }

    /// <summary>
    /// The number of bytes the first frame of <paramref name="source"/> takes, header, blocks and checksum: where the next
    /// frame, if any, begins. It reads the block headers, so the frame has to be there whole.
    /// </summary>
    /// <param name="source">Data that starts with a whole frame.</param>
    /// <returns>The frame's length.</returns>
    /// <exception cref="ZstdException">The input does not start with a whole zstd frame.</exception>
    public static int GetFrameCompressedLength(ReadOnlySpan<byte> source)
    {
        fixed (byte* src = source)
        {
            return (int)Native.Check(Lib.ZSTD_findFrameCompressedSize(src, (nuint)source.Length));
        }
    }

    /// <inheritdoc cref="GetFrameCompressedLength(ReadOnlySpan{byte})"/>
    public static int GetFrameCompressedLength(byte[] source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return GetFrameCompressedLength(source.AsSpan());
    }

    /// <summary>
    /// The ID of the dictionary the first frame of <paramref name="source"/> says it needs, as
    /// <see cref="ZstdDictionary.Id"/> gives it; 0 when it says none: it needs no dictionary, or one of raw content, or
    /// was compressed without <see cref="ZstdCompressionOptions.WriteDictionaryId"/>.
    /// </summary>
    /// <param name="source">A frame, or at least its header.</param>
    /// <returns>The ID, or 0.</returns>
    /// <exception cref="ZstdException">The input does not start with a whole zstd frame header.</exception>
    public static long GetFrameDictionaryId(ReadOnlySpan<byte> source)
    {
        var header = ReadFrameHeader(source);

        // A skippable frame needs none; libzstd puts its magic number's variant there.
        return header.frameType == ZSTD_FrameType_e.ZSTD_skippableFrame ? 0 : header.dictID;
    }

    /// <inheritdoc cref="GetFrameDictionaryId(ReadOnlySpan{byte})"/>
    public static long GetFrameDictionaryId(byte[] source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return GetFrameDictionaryId(source.AsSpan());
    }

    /// <summary>
    /// The window the first frame of <paramref name="source"/> asks for, in bytes: how much of its own output a
    /// decompressing stream keeps, and what <see cref="ZstdDecompressionOptions.MaxWindowLog"/> has to allow. 0 for a
    /// skippable frame. The number is what the input claims, not a checked fact.
    /// </summary>
    /// <param name="source">A frame, or at least its header.</param>
    /// <returns>The window size.</returns>
    /// <exception cref="ZstdException">The input does not start with a whole zstd frame header.</exception>
    public static long GetFrameWindowSize(ReadOnlySpan<byte> source)
    {
        var header = ReadFrameHeader(source);
        if (header.frameType == ZSTD_FrameType_e.ZSTD_skippableFrame)
        {
            return 0;
        }

        return header.windowSize <= long.MaxValue
            ? (long)header.windowSize
            : throw new ZstdException(ZstdErrorCode.FrameParameterWindowTooLarge, "The frame asks for a window too large.");
    }

    /// <inheritdoc cref="GetFrameWindowSize(ReadOnlySpan{byte})"/>
    public static long GetFrameWindowSize(byte[] source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return GetFrameWindowSize(source.AsSpan());
    }

    internal static ZSTD_FrameHeader ReadFrameHeader(ReadOnlySpan<byte> source)
    {
        ZSTD_FrameHeader header;
        nuint needed;
        fixed (byte* src = source)
        {
            needed = Lib.ZSTD_getFrameHeader(&header, src, (nuint)source.Length);
        }

        // 0 when the header was read, an error, or the number of bytes it takes to read it.
        return Native.Check(needed) == 0 ? header : throw Native.Truncated();
    }

    internal static void CheckLevel(int level, string name)
    {
        if (level < MinLevel || level > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(name, level, $"The level must be from {MinLevel} to {MaxLevel}.");
        }
    }
}

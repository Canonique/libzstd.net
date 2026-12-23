// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Canonique.LibZstd;
using Xunit;

namespace Canonique.LibZstd.Tests;

public sealed class ZstdPrefixTests
{
    // Random bytes compress only against an earlier version of themselves, so the size shows whether it was used.
    private static readonly byte[] Old = Random(200_000, 1);

    private static readonly byte[] New = Changed(Old);

    private static byte[] Random(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    private static byte[] Changed(byte[] data) => [.. data[..1000], 1, 2, 3, .. data[1000..150_000], .. data[160_000..], 4, 5];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANewVersionCompressesToWhatChanged(bool writeContentSize)
    {
        // Without a content size the decompressor produces the data through its streaming path.
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { WriteContentSize = writeContentSize });
        using var decompressor = new ZstdDecompressor();

        var frame = compressor.CompressWithPrefix(New, Old);
        Assert.True(frame.Length < 1000, $"{frame.Length}");
        Assert.Equal(New, decompressor.DecompressWithPrefix(frame, Old));
        Assert.Equal(New, decompressor.DecompressWithPrefix(frame, Old, New.Length));
        var back = new byte[New.Length];
        Assert.Equal(New.Length, decompressor.DecompressWithPrefix(frame, Old, back));
        Assert.Equal(New, back);

        var room = new byte[1000];
        Assert.Equal(frame.Length, compressor.CompressWithPrefix(New, Old, room));
        Assert.Equal(frame, room.AsSpan(0, frame.Length).ToArray());
    }

    [Fact]
    public void APrefixServesOneFrameAlone()
    {
        using var compressor = new ZstdCompressor();
        using var decompressor = new ZstdDecompressor();
        var frame = compressor.CompressWithPrefix(New, Old);

        var plain = compressor.Compress(New);
        Assert.True(plain.Length > New.Length / 2);
        Assert.Equal(New, Zstd.Decompress(plain));
        Assert.Equal(plain, compressor.CompressWithPrefix(New, Array.Empty<byte>()));

        decompressor.DecompressWithPrefix(frame, Old);
        Assert.Equal(New, decompressor.Decompress(plain));
        AssertNotTheData(() => decompressor.Decompress(frame));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void AFailedCallLeavesNoPrefixBehind(int workers)
    {
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Workers = workers, Checksum = true });
        using var decompressor = new ZstdDecompressor();
        var large = Enumerable.Repeat(Old, 20).SelectMany(bytes => bytes).ToArray();

        Assert.Throws<ZstdException>(() => compressor.CompressWithPrefix(large, Old, new byte[10]));
        var plain = compressor.Compress(New);
        Assert.Equal(New, Zstd.Decompress(plain));
        Assert.True(plain.Length > New.Length / 2);

        var frame = compressor.CompressWithPrefix(New, Old);
        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(frame, Old, 10));
        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(frame, Old, new byte[10]));
        AssertNotTheData(() => decompressor.Decompress(frame));
        Assert.Equal(New, decompressor.DecompressWithPrefix(frame, Old));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void APrefixCanFollowACallThatFailed(int workers)
    {
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Workers = workers });
        using var decompressor = new ZstdDecompressor();
        var large = Enumerable.Repeat(Old, 20).SelectMany(bytes => bytes).ToArray();
        var frame = compressor.CompressWithPrefix(New, Old);

        // Both contexts are now in the middle of a frame.
        Assert.False(compressor.TryCompress(large, new byte[10], out _));
        Assert.Equal(New, decompressor.DecompressWithPrefix(compressor.CompressWithPrefix(New, Old), Old));
        var unsized = new MemoryStream();
        using (var stream = new ZstdStream(unsized, CompressionMode.Compress, leaveOpen: true))
        {
            stream.Write(large);
        }

        Assert.Throws<ZstdException>(() => decompressor.Decompress(unsized.ToArray(), 1000));
        Assert.Equal(New, decompressor.DecompressWithPrefix(frame, Old));
        Assert.Throws<ZstdException>(() => decompressor.Decompress(unsized.ToArray(), 1000));
        var back = new byte[New.Length];
        Assert.Equal(New.Length, decompressor.DecompressWithPrefix(frame, Old, back));
        Assert.Equal(New, back);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnotherPrefixIsToldByTheChecksum(bool writeContentSize)
    {
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Checksum = true, WriteContentSize = writeContentSize });
        using var decompressor = new ZstdDecompressor();
        var frame = compressor.CompressWithPrefix(New, Old);

        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(frame, Random(Old.Length, 2)));
        Assert.Equal(New, decompressor.DecompressWithPrefix(frame, Old));
    }

    [Fact]
    public void APrefixBeyondTheWindowIsNotReached()
    {
        // The data is the start of the prefix, so every byte of it lies 4 MiB back: beyond level 3's 2 MiB window.
        var prefix = Random(4 << 20, 3);
        var data = prefix[..(1 << 20)];
        using var narrow = new ZstdCompressor();
        using var wide = new ZstdCompressor(new ZstdCompressionOptions { WindowLog = 23, LongDistanceMatching = true });
        using var decompressor = new ZstdDecompressor();

        var missed = narrow.CompressWithPrefix(data, prefix);
        Assert.True(missed.Length > data.Length / 2, $"{missed.Length}");
        Assert.Equal(data, decompressor.DecompressWithPrefix(missed, prefix));

        var found = wide.CompressWithPrefix(data, prefix);
        Assert.True(found.Length < data.Length / 100, $"{found.Length}");
        Assert.Equal(data, decompressor.DecompressWithPrefix(found, prefix));
    }

    [Fact]
    public void ADictionaryAndAPrefixExcludeEachOther()
    {
        using var dictionary = new ZstdDictionary(Old);
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        using var decompressor = new ZstdDecompressor(dictionary);
        var frame = compressor.Compress(New);

        Assert.Throws<InvalidOperationException>(() => compressor.CompressWithPrefix(New, Old));
        Assert.Throws<InvalidOperationException>(() => decompressor.DecompressWithPrefix(frame, Old));
        Assert.Throws<InvalidOperationException>(() => decompressor.DecompressWithPrefix(frame, Old, new byte[New.Length]));

        // The dictionary is still there.
        Assert.True(compressor.Compress(New).Length < 1000);
        Assert.Equal(New, decompressor.Decompress(frame));
    }

    // libzstd would write over what it still has to read.
    [Fact]
    public void TheDestinationMayTouchThePrefixButNotOverlapIt()
    {
        using var compressor = new ZstdCompressor();
        using var decompressor = new ZstdDecompressor();
        var frame = compressor.CompressWithPrefix(New, Old);
        byte[] memory = [.. Old, .. new byte[New.Length]];

        Assert.Equal("destination", Assert.Throws<ArgumentException>(() => compressor.CompressWithPrefix(New, memory, memory)).ParamName);
        Assert.Equal("destination", Assert.Throws<ArgumentException>(() => decompressor.DecompressWithPrefix(frame, memory, memory)).ParamName);
        Assert.Throws<ArgumentException>(() => decompressor.DecompressWithPrefix(frame, memory.AsSpan(0, Old.Length), memory.AsSpan(Old.Length - 1)));
        Assert.Equal(Old, memory.AsSpan(0, Old.Length).ToArray());

        Assert.Equal(New.Length, decompressor.DecompressWithPrefix(frame, memory.AsSpan(0, Old.Length), memory.AsSpan(Old.Length)));
        Assert.Equal(New, memory.AsSpan(Old.Length).ToArray());
    }

    [Fact]
    public void APrefixTakesOneWholeFrame()
    {
        using var compressor = new ZstdCompressor();
        using var decompressor = new ZstdDecompressor();
        var frame = compressor.CompressWithPrefix(New, Old);
        byte[] two = [.. frame, .. Zstd.Compress(New)];

        Assert.Equal(ZstdErrorCode.SourceSizeWrong, Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(two, Old)).ErrorCode);
        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(two, Old, new byte[New.Length * 2]));
        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(frame[..^1], Old));
        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(Array.Empty<byte>(), Old));
        Assert.Throws<ZstdException>(() => decompressor.DecompressWithPrefix(Old, Old));
        Assert.Throws<ArgumentOutOfRangeException>(() => decompressor.DecompressWithPrefix(frame, Old, -1));
    }

    [Fact]
    public void MissingAndDisposedArgumentsAreSaid()
    {
        var compressor = new ZstdCompressor();
        var decompressor = new ZstdDecompressor();
        Assert.Equal("prefix", Assert.Throws<ArgumentNullException>(() => compressor.CompressWithPrefix(New, (byte[])null!)).ParamName);
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(() => compressor.CompressWithPrefix((byte[])null!, Old)).ParamName);
        Assert.Equal("destination", Assert.Throws<ArgumentNullException>(() => compressor.CompressWithPrefix(New, Old, (byte[])null!)).ParamName);
        Assert.Equal("prefix", Assert.Throws<ArgumentNullException>(() => decompressor.DecompressWithPrefix(New, (byte[])null!)).ParamName);
        Assert.Equal("destination", Assert.Throws<ArgumentNullException>(() => decompressor.DecompressWithPrefix(New, Old, (byte[])null!)).ParamName);

        compressor.Dispose();
        decompressor.Dispose();
        Assert.Throws<ObjectDisposedException>(() => compressor.CompressWithPrefix(New, Old));
        Assert.Throws<ObjectDisposedException>(() => decompressor.DecompressWithPrefix(Zstd.Compress(New), Old));
    }

    // Without the prefix a frame that refers to it is an error, or wrong bytes when it happens to decode.
    private static void AssertNotTheData(Func<byte[]> decompress)
    {
        try
        {
            Assert.NotEqual(New, decompress());
        }
        catch (ZstdException)
        {
        }
    }
}

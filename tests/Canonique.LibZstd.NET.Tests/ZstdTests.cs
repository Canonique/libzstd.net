// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Canonique.LibZstd;
using Xunit;

namespace Canonique.LibZstd.Tests;

public sealed class ZstdTests
{
    private static readonly byte[] Text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 3000).Select(i => $"line {i % 97}: zstandard from .NET\n")));

    private static byte[] Random(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    [Fact]
    public void OneShotGoesThereAndBack()
    {
        var frame = Zstd.Compress(Text);
        Assert.True(frame.Length < Text.Length / 10);
        Assert.Equal(Text.Length, Zstd.GetFrameContentLength(frame));
        Assert.Equal(Text, Zstd.Decompress(frame));
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(1)]
    [InlineData(19)]
    public void EveryKindOfLevelWorks(int level)
        => Assert.Equal(Text, Zstd.Decompress(Zstd.Compress(Text, level)));

    [Fact]
    public void LevelsAreCheckedAgainstLibZstd()
    {
        Assert.Equal(22, Zstd.MaxLevel);
        Assert.True(Zstd.MinLevel < 0);
        Assert.Equal(new Version(1, 6, 0), Zstd.LibraryVersion);
        Assert.Throws<ArgumentOutOfRangeException>(() => Zstd.Compress(Text, Zstd.MaxLevel + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressor(new ZstdCompressionOptions { WindowLog = 99 }));
    }

    [Fact]
    public void SpansAndTheTryFormWork()
    {
        var destination = new byte[Zstd.GetMaxCompressedLength(Text.Length)];
        var written = Zstd.Compress(Text, destination);
        var back = new byte[Text.Length];
        Assert.Equal(Text.Length, Zstd.Decompress(destination.AsSpan(0, written), back));
        Assert.Equal(Text, back);

        using var compressor = new ZstdCompressor();
        Assert.False(compressor.TryCompress(Random(10_000, 1), new byte[100], out var none));
        Assert.Equal(0, none);
        Assert.True(compressor.TryCompress(Text, destination, out written));
        Assert.Equal(Text, Zstd.Decompress(destination.AsSpan(0, written)));
    }

    [Fact]
    public void ACompressorIsReusedWithItsOptions()
    {
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Level = 7, Checksum = true, Workers = 2, LongDistanceMatching = true });
        using var decompressor = new ZstdDecompressor();
        for (var i = 0; i < 5; i++)
        {
            var data = Text.Concat(Random(1000, i)).ToArray();
            Assert.Equal(data, decompressor.Decompress(compressor.Compress(data)));
        }
    }

    [Fact]
    public void AWrongChecksumIsCaught()
    {
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Checksum = true });
        var frame = compressor.Compress(Text);
        frame[^1] ^= 0xFF;
        var error = Assert.Throws<ZstdException>(() => Zstd.Decompress(frame));
        Assert.Equal(ZstdErrorCode.ChecksumWrong, error.ErrorCode);
    }

    [Fact]
    public void BadInputIsAnException()
    {
        Assert.Equal(ZstdErrorCode.PrefixUnknown, Assert.Throws<ZstdException>(() => Zstd.Decompress("not zstd"u8)).ErrorCode);
        var frame = Zstd.Compress(Text);
        Assert.Throws<ZstdException>(() => Zstd.Decompress(frame.AsSpan(0, frame.Length - 5)));
        Assert.Throws<ZstdException>(() => Zstd.Decompress(frame, new byte[10]));
    }

    [Fact]
    public void MaxLengthStopsALargeOutput()
    {
        var zeros = new byte[1 << 20];
        var frame = Zstd.Compress(zeros);
        Assert.Equal(ZstdErrorCode.DestinationSizeTooSmall, Assert.Throws<ZstdException>(() => Zstd.Decompress(frame, 1000)).ErrorCode);
        Assert.Equal(zeros, Zstd.Decompress(frame, zeros.Length));
    }

    [Fact]
    public void FramesWithoutASizeAndManyFramesDecompress()
    {
        using var buffer = new MemoryStream();
        using (var stream = new ZstdStream(buffer, CompressionMode.Compress, leaveOpen: true))
        {
            stream.Write(Text);
        }

        Assert.Equal(-1, Zstd.GetFrameContentLength(buffer.ToArray()));
        var two = buffer.ToArray().Concat(Zstd.Compress(Text)).ToArray();
        Assert.Equal(Text.Concat(Text).ToArray(), Zstd.Decompress(two));
    }

    [Fact]
    public async Task StreamsGoThereAndBack()
    {
        var data = Text.Concat(Random(200_000, 7)).Concat(Text).ToArray();
        using var buffer = new MemoryStream();
        await using (var stream = new ZstdStream(buffer, new ZstdCompressionOptions { Level = 5, Checksum = true }, leaveOpen: true))
        {
            for (var at = 0; at < data.Length; at += 7777)
            {
                await stream.WriteAsync(data.AsMemory(at, Math.Min(7777, data.Length - at)));
            }
        }

        buffer.Position = 0;
        using var reader = new ZstdStream(buffer, CompressionMode.Decompress, leaveOpen: true);
        var back = new MemoryStream();
        await reader.CopyToAsync(back, 1000);
        Assert.Equal(data, back.ToArray());

        buffer.Position = 0;
        Assert.Equal(data, DecompressSync(buffer));
    }

    private static byte[] DecompressSync(Stream source)
    {
        using var syncReader = new ZstdStream(source, CompressionMode.Decompress);
        using var sync = new MemoryStream();
        syncReader.CopyTo(sync);
        return sync.ToArray();
    }

    [Fact]
    public void AFlushedStreamIsReadableSoFar()
    {
        using var buffer = new MemoryStream();
        using var writer = new ZstdStream(buffer, CompressionMode.Compress, leaveOpen: true);
        writer.Write(Text);
        writer.Flush();
        using var reader = new ZstdStream(new MemoryStream(buffer.ToArray()), CompressionMode.Decompress);
        var read = new byte[Text.Length];
        reader.ReadExactly(read);
        Assert.Equal(Text, read);
        Assert.Throws<ZstdException>(() => reader.ReadByte());
    }

    [Fact]
    public void AStreamDoesOnlyItsOwnDirection()
    {
        using var compressing = new ZstdStream(new MemoryStream(), CompressionMode.Compress);
        Assert.False(compressing.CanRead);
        Assert.Throws<NotSupportedException>(() => compressing.ReadByte());
        using var decompressing = new ZstdStream(new MemoryStream(), CompressionMode.Decompress);
        Assert.False(decompressing.CanWrite);
        Assert.Throws<NotSupportedException>(() => decompressing.WriteByte(1));
        Assert.Equal(-1, decompressing.ReadByte());
    }

    [Fact]
    public void ADictionaryMakesSmallInputsSmaller()
    {
        var samples = Enumerable.Range(0, 1000)
            .Select(i => Encoding.UTF8.GetBytes($"{{\"id\":{i},\"name\":\"item {i}\",\"kind\":\"{(i % 3 == 0 ? "alpha" : "beta")}\",\"ok\":true,\"tags\":[\"a\",\"b\"]}}"))
            .ToArray();
        using var dictionary = ZstdDictionary.Train(samples, 4096);
        Assert.NotEqual(0, dictionary.Id);

        var one = samples[500];
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        var withDictionary = compressor.Compress(one);
        Assert.True(withDictionary.Length < Zstd.Compress(one).Length);

        using var decompressor = new ZstdDecompressor(dictionary);
        Assert.Equal(one, decompressor.Decompress(withDictionary));
        Assert.Equal(ZstdErrorCode.DictionaryWrong, Assert.Throws<ZstdException>(() => Zstd.Decompress(withDictionary)).ErrorCode);

        using var buffer = new MemoryStream();
        using (var stream = new ZstdStream(buffer, new ZstdCompressionOptions { Dictionary = dictionary }, leaveOpen: true))
        {
            stream.Write(one);
        }

        buffer.Position = 0;
        using var reader = new ZstdStream(buffer, new ZstdDecompressionOptions { Dictionary = dictionary });
        var back = new MemoryStream();
        reader.CopyTo(back);
        Assert.Equal(one, back.ToArray());
    }

    [Fact]
    public void ADisposedDictionaryStaysAliveForItsUsers()
    {
        var dictionary = new ZstdDictionary(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("shared words ", 50))));
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        using var decompressor = new ZstdDecompressor(dictionary);
        dictionary.Dispose();
        var data = Encoding.UTF8.GetBytes("shared words shared words");
        Assert.Equal(data, decompressor.Decompress(compressor.Compress(data)));
        Assert.Throws<ObjectDisposedException>(() => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary }));
    }

    [Fact]
    public void TheErrorCodesAreLibZstds()
    {
        var native = Enum.GetValues<Canonique.InvokeLibZstd.ZSTD_ErrorCode>()
            .Where(code => code != Canonique.InvokeLibZstd.ZSTD_ErrorCode.ZSTD_error_maxCode)
            .Select(code => (int)code)
            .Order();
        Assert.Equal(native, Enum.GetValues<ZstdErrorCode>().Select(code => (int)code).Order());
    }
}

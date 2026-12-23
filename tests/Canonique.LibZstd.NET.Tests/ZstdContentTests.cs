// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Canonique.InvokeLibZstd;
using Canonique.LibZstd;
using Xunit;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd.Tests;

// Known content lengths, what a frame header says, dictionaries of the caller's content, and memory use.
public sealed class ZstdContentTests
{
    private static readonly byte[] Text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 3000).Select(i => $"line {i % 97}: zstandard from .NET\n")));

    private static readonly byte[][] Samples = [.. Enumerable.Range(0, 500).Select(i => Encoding.UTF8.GetBytes(
        $"{{\"id\":{i},\"name\":\"item {i * 7919 % 1000}\",\"kind\":\"{(i % 3 == 0 ? "alpha" : "beta")}\",\"ok\":true,\"tags\":[\"a{i % 11}\",\"b{i % 13}\"]}}"))];

    private static readonly byte[] Content = [.. Samples.Take(30).SelectMany(sample => sample)];

    private static byte[] Skippable(int length)
    {
        var frame = new byte[8 + length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, 0x184D2A55);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), (uint)length);
        return frame;
    }

    // The synchronous calls of the asynchronous tests.
    private static void Put(Stream stream, ReadOnlySpan<byte> data) => stream.Write(data);

    private static void Close(Stream stream) => stream.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStreamToldItsLengthWritesIt(bool asynchronous)
    {
        var compressed = new MemoryStream();
        var stream = new ZstdStream(compressed, new ZstdCompressionOptions { Checksum = true }, Text.Length, leaveOpen: true);
        await using (stream.ConfigureAwait(true))
        {
            for (var at = 0; at < Text.Length; at += 1000)
            {
                var part = Text.AsMemory(at, Math.Min(1000, Text.Length - at));
                if (asynchronous)
                {
                    await stream.WriteAsync(part, CancellationToken.None);
                    await stream.FlushAsync(CancellationToken.None);
                }
                else
                {
                    Put(stream, part.Span);
                }
            }
        }

        var frame = compressed.ToArray();
        Assert.Equal(Text.Length, Zstd.GetFrameContentLength(frame));
        Assert.Equal(Text, Zstd.Decompress(frame));
    }

    [Fact]
    public void AKnownLengthReachesEveryKindOfOptions()
    {
        using var dictionary = ZstdDictionary.Train(Samples, 4096);
        ZstdCompressionOptions[] all =
        [
            new() { Workers = 2 },
            new() { Dictionary = dictionary },
            new() { Dictionary = dictionary, SearchLog = 4 },
            new() { WriteContentSize = false },
        ];
        foreach (var options in all)
        {
            var compressed = new MemoryStream();
            using (var stream = new ZstdStream(compressed, options, Samples[3].Length, leaveOpen: true))
            {
                stream.Write(Samples[3]);
            }

            var frame = compressed.ToArray();
            Assert.Equal(options.WriteContentSize ? Samples[3].Length : -1, Zstd.GetFrameContentLength(frame));
            using var decompressor = new ZstdDecompressor(new ZstdDecompressionOptions { Dictionary = options.Dictionary });
            Assert.Equal(Samples[3], decompressor.Decompress(frame));
        }

        var empty = new MemoryStream();
        new ZstdStream(empty, new ZstdCompressionOptions(), 0, leaveOpen: true).Dispose();
        Assert.Equal(0, Zstd.GetFrameContentLength(empty.ToArray()));
        Assert.Empty(Zstd.Decompress(empty.ToArray()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public async Task FewerBytesThanToldIsSaidAndNoFrameIsEnded(int written)
    {
        foreach (var asynchronous in new[] { false, true })
        {
            var compressed = new MemoryStream();
            var stream = new ZstdStream(compressed, new ZstdCompressionOptions(), 11);
            Put(stream, Text.AsSpan(0, written));
            var thrown = asynchronous
                ? await Assert.ThrowsAsync<ZstdException>(() => stream.DisposeAsync().AsTask())
                : Assert.Throws<ZstdException>(stream.Dispose);
            Assert.Equal(ZstdErrorCode.SourceSizeWrong, thrown.ErrorCode);
            Assert.Contains($"11 bytes of content and {written} were written", thrown.Message, StringComparison.Ordinal);

            // The base stream is closed all the same, and disposing again says nothing.
            Assert.False(compressed.CanWrite);
            Close(stream);
            if (compressed.ToArray() is { Length: > 0 } cut)
            {
                Assert.Throws<ZstdException>(() => Zstd.Decompress(cut));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MoreBytesThanToldIsSaidAtTheWrite(bool asynchronous)
    {
        var compressed = new MemoryStream();
        var stream = new ZstdStream(compressed, new ZstdCompressionOptions(), 100, leaveOpen: true);
        Put(stream, Text.AsSpan(0, 60));
        var thrown = asynchronous
            ? await Assert.ThrowsAsync<ZstdException>(() => stream.WriteAsync(Text.AsMemory(0, 41), CancellationToken.None).AsTask())
            : Assert.Throws<ZstdException>(() => stream.Write(Text, 0, 41));
        Assert.Equal(ZstdErrorCode.SourceSizeWrong, thrown.ErrorCode);

        // As after any failed write: the frame is not ended, so nobody takes the first bytes for all.
        Assert.Throws<IOException>(() => stream.Write(Text, 0, 40));
        Close(stream);
        Assert.Throws<ZstdException>(() => Zstd.Decompress([.. compressed.ToArray(), 0]));
    }

    [Fact]
    public void ANegativeLengthIsRefused()
        => Assert.Equal("contentLength", Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdStream(new MemoryStream(), new ZstdCompressionOptions(), -1)).ParamName);

    [Fact]
    public void TheFirstFramesLengthSplitsFramesApart()
    {
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Checksum = true });
        var first = compressor.Compress(Text);
        var second = compressor.Compress(Samples[0]);
        byte[] both = [.. first, .. Skippable(5), .. second];

        Assert.Equal(first.Length, Zstd.GetFrameCompressedLength(both));
        Assert.Equal(13, Zstd.GetFrameCompressedLength(both.AsSpan(first.Length)));
        Assert.Equal(Samples[0], Zstd.Decompress(both.AsSpan(first.Length + 13)));

        Assert.Equal(ZstdErrorCode.SourceSizeWrong, Assert.Throws<ZstdException>(() => Zstd.GetFrameCompressedLength(first[..^1])).ErrorCode);
        Assert.Throws<ZstdException>(() => Zstd.GetFrameCompressedLength(Text));
        Assert.Throws<ZstdException>(() => Zstd.GetFrameCompressedLength([]));
        Assert.Throws<ArgumentNullException>(() => Zstd.GetFrameCompressedLength((byte[])null!));
    }

    [Fact]
    public void AFrameHeaderSaysItsDictionaryAndWindow()
    {
        using var dictionary = ZstdDictionary.Train(Samples, 4096);
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        var frame = compressor.Compress(Samples[5]);

        Assert.Equal(dictionary.Id, Zstd.GetFrameDictionaryId(frame));
        Assert.Equal(dictionary.Id, Zstd.GetFrameDictionaryId(frame.AsSpan(0, 12)));
        Assert.Equal(0, Zstd.GetFrameDictionaryId(Zstd.Compress(Text)));
        Assert.Equal(0, Zstd.GetFrameDictionaryId(Skippable(3)));
        Assert.Equal(0, Zstd.GetFrameWindowSize(Skippable(3)));

        // A frame that fits its window says its content as the window; a stream's says the window it was given.
        Assert.Equal(Text.Length, Zstd.GetFrameWindowSize(Zstd.Compress(Text)));
        var streamed = new MemoryStream();
        using (var stream = new ZstdStream(streamed, new ZstdCompressionOptions { WindowLog = 20 }, leaveOpen: true))
        {
            stream.Write(Text);
        }

        Assert.Equal(1 << 20, Zstd.GetFrameWindowSize(streamed.ToArray()));
        Assert.Throws<ZstdException>(() => Zstd.GetFrameDictionaryId(frame.AsSpan(0, 3)));
        Assert.Throws<ZstdException>(() => Zstd.GetFrameWindowSize(Text));
        Assert.Throws<ArgumentNullException>(() => Zstd.GetFrameDictionaryId((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Zstd.GetFrameWindowSize((byte[])null!));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(123456L)]
    [InlineData(4294967295L)]
    public void ADictionaryIsMadeOfContentOfTheCaller(long id)
    {
        using var dictionary = ZstdDictionary.FromContent(Content, Samples, 5, id);

        Assert.Equal(id == 0 ? dictionary.Id : id, dictionary.Id);
        Assert.NotEqual(0, dictionary.Id);
        Assert.Equal(5, dictionary.Level);
        Assert.True(dictionary.HeaderLength > 8);
        Assert.Equal(Content, dictionary.Data[dictionary.HeaderLength..].ToArray());

        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        using var decompressor = new ZstdDecompressor(dictionary);
        var frame = compressor.Compress(Samples[400]);
        Assert.True(frame.Length < Zstd.Compress(Samples[400]).Length * 3 / 4);
        Assert.Equal(dictionary.Id, Zstd.GetFrameDictionaryId(frame));
        Assert.Equal(Samples[400], decompressor.Decompress(frame));
    }

    [Fact]
    public void EveryFormOfContentAndSamplesMakesTheSameDictionary()
    {
        var memories = Samples.Select(sample => new ReadOnlyMemory<byte>(sample)).ToArray();
        using var expected = ZstdDictionary.FromContent(Content, Samples);
        using var fromSpan = ZstdDictionary.FromContent(Content.AsSpan(), Samples);
        using var fromMemories = ZstdDictionary.FromContent(Content, memories);
        using var fromBoth = ZstdDictionary.FromContent(Content.AsSpan(), memories);

        Assert.All([fromSpan, fromMemories, fromBoth], other => Assert.Equal(expected.Data.ToArray(), other.Data.ToArray()));

        // Content too short for libzstd is padded between the header and it.
        using var tiny = ZstdDictionary.FromContent("abc"u8.ToArray(), Samples);
        Assert.Equal(tiny.HeaderLength + 8, tiny.Data.Length);
        Assert.EndsWith("abc", Encoding.UTF8.GetString(tiny.Data.Span[^3..]), StringComparison.Ordinal);
    }

    [Fact]
    public void WhatCannotBeADictionaryIsRefused()
    {
        Assert.Equal("content", Assert.Throws<ArgumentException>(() => ZstdDictionary.FromContent([], Samples)).ParamName);
        Assert.Equal("samples", Assert.Throws<ArgumentException>(() => ZstdDictionary.FromContent(Content, Array.Empty<byte[]>())).ParamName);
        Assert.Equal("samples", Assert.Throws<ArgumentException>(() => ZstdDictionary.FromContent(Content, new byte[][] { null! })).ParamName);
        Assert.Equal("samples", Assert.Throws<ArgumentNullException>(() => ZstdDictionary.FromContent(Content, (byte[][])null!)).ParamName);
        Assert.Equal("content", Assert.Throws<ArgumentNullException>(() => ZstdDictionary.FromContent((byte[])null!, Samples)).ParamName);
        Assert.Equal("id", Assert.Throws<ArgumentOutOfRangeException>(() => ZstdDictionary.FromContent(Content, Samples, id: -1)).ParamName);
        Assert.Equal("id", Assert.Throws<ArgumentOutOfRangeException>(() => ZstdDictionary.FromContent(Content, Samples, id: 1L << 32)).ParamName);
        Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => ZstdDictionary.FromContent(Content, Samples, Zstd.MaxLevel + 1)).ParamName);
    }

    [Fact]
    public void AHeaderIsOnlyThatOfAZstdDictionary()
    {
        using var raw = new ZstdDictionary(Text);
        using var tiny = new ZstdDictionary(new byte[] { 0x37, 0xA4, 0x30, 0xEC });
        using var broken = new ZstdDictionary([0x37, 0xA4, 0x30, 0xEC, 1, 0, 0, 0, .. Enumerable.Repeat((byte)0xFF, 100)]);
        using var trained = ZstdDictionary.Train(Samples, 4096);

        Assert.Equal(0, raw.HeaderLength);
        Assert.Equal(0, tiny.HeaderLength);
        Assert.InRange(trained.HeaderLength, 9, trained.Data.Length - 1);
        Assert.Equal(ZstdErrorCode.DictionaryCorrupted, Assert.Throws<ZstdException>(() => broken.HeaderLength).ErrorCode);
    }

    [Fact]
    public void RawContentMayStartLikeAZstdDictionary()
    {
        // The magic number, then bytes that are no dictionary's tables: raw content only when said to be.
        byte[] content = [0x37, 0xA4, 0x30, 0xEC, 9, 0, 0, 0, .. Enumerable.Repeat((byte)0xFF, 100), .. Content];
        using var auto = new ZstdDictionary(content);
        using var raw = new ZstdDictionary(content, ZstdDictionaryContentType.RawContent, 7);

        Assert.Equal(9, auto.Id);
        Assert.Equal(ZstdDictionaryContentType.Auto, auto.ContentType);
        Assert.Equal((0L, 7, 0), (raw.Id, raw.Level, raw.HeaderLength));
        Assert.Equal(ZstdDictionaryContentType.RawContent, raw.ContentType);
        Assert.Throws<ZstdException>(() => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = auto }));
        Assert.Throws<ZstdException>(() => new ZstdDecompressor(auto));

        foreach (var options in new ZstdCompressionOptions[] { new() { Dictionary = raw }, new() { Dictionary = raw, SearchLog = 4 } })
        {
            using var compressor = new ZstdCompressor(options);
            var frame = compressor.Compress(Content);
            Assert.True(frame.Length < 100, $"{frame.Length}");
            Assert.Equal(0, Zstd.GetFrameDictionaryId(frame));
            using var decompressor = new ZstdDecompressor(raw);
            Assert.Equal(Content, decompressor.Decompress(frame));
            Assert.Equal(Content, decompressor.Decompress(frame));

            using var stream = new ZstdStream(new MemoryStream(frame), new ZstdDecompressionOptions { Dictionary = raw });
            var back = new MemoryStream();
            stream.CopyTo(back);
            Assert.Equal(Content, back.ToArray());
        }

        raw.Dispose();
        Assert.Throws<ObjectDisposedException>(() => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = raw }));
        Assert.Throws<ObjectDisposedException>(() => new ZstdDecompressor(raw));
    }

    [Fact]
    public void OnlyAZstdDictionaryIsAFullDictionary()
    {
        using var trained = ZstdDictionary.Train(Samples, 4096);
        using var full = new ZstdDictionary(trained.Data.ToArray(), ZstdDictionaryContentType.FullDictionary);
        using var fromSpan = new ZstdDictionary(trained.Data.Span, ZstdDictionaryContentType.Auto);
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = full });
        using var decompressor = new ZstdDecompressor(full);

        Assert.Equal((trained.Id, trained.HeaderLength), (full.Id, full.HeaderLength));
        Assert.Equal(trained.Id, fromSpan.Id);
        Assert.Equal(Samples[7], decompressor.Decompress(compressor.Compress(Samples[7])));

        Assert.Equal(ZstdErrorCode.DictionaryWrong, Assert.Throws<ZstdException>(() => new ZstdDictionary(Text, ZstdDictionaryContentType.FullDictionary)).ErrorCode);
        byte[] broken = [0x37, 0xA4, 0x30, 0xEC, 1, 0, 0, 0, .. Enumerable.Repeat((byte)0xFF, 100)];
        Assert.Equal(ZstdErrorCode.DictionaryCorrupted, Assert.Throws<ZstdException>(() => new ZstdDictionary(broken, ZstdDictionaryContentType.FullDictionary)).ErrorCode);
        Assert.Equal("contentType", Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdDictionary(Text, (ZstdDictionaryContentType)3)).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentNullException>(() => new ZstdDictionary((byte[])null!, ZstdDictionaryContentType.Auto)).ParamName);
        Assert.Equal("data", Assert.Throws<ArgumentException>(() => new ZstdDictionary(Array.Empty<byte>(), ZstdDictionaryContentType.RawContent)).ParamName);
    }

    [Fact]
    public void TheContentTypesAndTheDefaultLevelAreLibZstds()
    {
        Assert.Equal(Enum.GetValues<ZSTD_dictContentType_e>().Select(value => (int)value), Enum.GetValues<ZstdDictionaryContentType>().Select(value => (int)value));
        Assert.Equal(Zstd.DefaultLevel, Lib.ZSTD_defaultCLevel());
    }

    [Fact]
    public void MemoryUseIsSaid()
    {
        using var dictionary = new ZstdDictionary(Text, 19);
        Assert.Equal(0, dictionary.GetMemoryUsage());

        using var compressor = new ZstdCompressor(19);
        var before = compressor.GetMemoryUsage();
        Assert.True(before > 0);
        compressor.Compress(Text);
        Assert.True(compressor.GetMemoryUsage() > before);

        using var user = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        var digested = dictionary.GetMemoryUsage();
        Assert.True(digested > 0);
        using var decompressor = new ZstdDecompressor(dictionary);
        Assert.True(dictionary.GetMemoryUsage() > digested);
        Assert.True(decompressor.GetMemoryUsage() > 0);

        var streamed = new MemoryStream();
        var writer = new ZstdStream(streamed, CompressionMode.Compress, leaveOpen: true);
        var empty = writer.GetMemoryUsage();
        Assert.True(empty > 0);
        writer.Write(Text);
        Assert.True(writer.GetMemoryUsage() > empty + 1_000_000);
        writer.Dispose();

        // A frame of unknown length: the reader keeps a window of it.
        streamed.Position = 0;
        using var reader = new ZstdStream(streamed, CompressionMode.Decompress);
        var idle = reader.GetMemoryUsage();
        Assert.True(idle > 0);
        reader.CopyTo(Stream.Null);
        Assert.True(reader.GetMemoryUsage() > idle + 1_000_000);
    }

    [Fact]
    public async Task MemoryUseIsNotAskedOfTheDisposedOrTheBusy()
    {
        var dictionary = new ZstdDictionary(Text);
        var compressor = new ZstdCompressor();
        var decompressor = new ZstdDecompressor();
        var stream = new ZstdStream(new MemoryStream(), CompressionMode.Compress);
        dictionary.Dispose();
        compressor.Dispose();
        decompressor.Dispose();
        Close(stream);
        Assert.Throws<ObjectDisposedException>(() => dictionary.GetMemoryUsage());
        Assert.Throws<ObjectDisposedException>(() => compressor.GetMemoryUsage());
        Assert.Throws<ObjectDisposedException>(() => decompressor.GetMemoryUsage());
        Assert.Throws<ObjectDisposedException>(() => stream.GetMemoryUsage());

        using var gate = new ManualResetEventSlim();
        using var entered = new ManualResetEventSlim();
        var blocked = new ZstdStream(new BlockingStream(entered, gate), CompressionMode.Compress);
        var writing = Task.Run(() => { blocked.Write(Text); blocked.Flush(); }, CancellationToken.None);
        entered.Wait();
        Assert.Throws<InvalidOperationException>(() => blocked.GetMemoryUsage());
        gate.Set();
        await writing;

        // Refused, not broken.
        Assert.True(blocked.GetMemoryUsage() > 0);
        Close(blocked);
    }

    private sealed class BlockingStream(ManualResetEventSlim entered, ManualResetEventSlim gate) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            entered.Set();
            gate.Wait();
            base.Write(buffer, offset, count);
        }
    }
}

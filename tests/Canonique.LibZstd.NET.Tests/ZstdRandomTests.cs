// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using Canonique.LibZstd;
using Xunit;

namespace Canonique.LibZstd.Tests;

// Random inputs from fixed seeds, so a failure repeats.
public sealed class ZstdRandomTests
{
    // Runs of one byte, copies of what came before and noise, so there is something to find and something not to.
    private static byte[] Data(Random random, int length)
    {
        var data = new byte[length];
        var at = 0;
        while (at < length)
        {
            var run = Math.Min(length - at, 1 + random.Next(random.Next(2) == 0 ? 100 : 5000));
            switch (random.Next(3))
            {
                case 0:
                    data.AsSpan(at, run).Fill((byte)random.Next(256));
                    break;
                case 1 when at > 0:
                    var from = random.Next(at);
                    for (var i = 0; i < run; i++)
                    {
                        data[at + i] = data[from + i];
                    }

                    break;
                default:
                    random.NextBytes(data.AsSpan(at, run));
                    break;
            }

            at += run;
        }

        return data;
    }

    private static int Length(Random random)
        => random.Next(4) switch
        {
            0 => random.Next(10),
            1 => random.Next(1000),
            2 => (128 * 1024) + random.Next(-3, 4),
            _ => random.Next(600_000),
        };

    [Fact]
    public void OneShotRoundTripsAtRandomSizesAndLevels()
    {
        for (var seed = 0; seed < 150; seed++)
        {
            var random = new Random(seed);
            var data = Data(random, Length(random));
            var level = random.Next(20) == 0 ? random.Next(17, 23) : random.Next(-20, 10);
            using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Level = level, Checksum = random.Next(2) == 0 });
            var frame = compressor.Compress(data);

            Assert.Equal(data.Length, Zstd.GetFrameContentLength(frame));
            Assert.Equal(data, Zstd.Decompress(frame));
            Assert.Equal(data, Zstd.Decompress(frame, data.Length));
            var exact = new byte[data.Length];
            Assert.Equal(data.Length, Zstd.Decompress(frame, exact));
            Assert.Equal(data, exact);
            if (data.Length > 0)
            {
                Assert.Throws<ZstdException>(() => Zstd.Decompress(frame, data.Length - 1));
                Assert.Throws<ZstdException>(() => Zstd.Decompress(frame, new byte[data.Length - 1]));
                Assert.False(compressor.TryCompress(data, new byte[8], out _));
                var room = new byte[Zstd.GetMaxCompressedLength(data.Length)];
                Assert.True(compressor.TryCompress(data, room, out var written));
                Assert.Equal(frame, room[..written]);
            }
        }
    }

    [Fact]
    public async Task StreamsRoundTripInOddChunks()
    {
        var cancel = System.Threading.CancellationToken.None;
        for (var seed = 0; seed < 80; seed++)
        {
            var random = new Random(seed);
            var data = Data(random, Length(random));
            var options = new ZstdCompressionOptions
            {
                Level = random.Next(-5, 8),
                Checksum = random.Next(2) == 0,
                Workers = random.Next(5) == 0 ? 2 : 0,
            };
            var asynchronous = random.Next(2) == 0;

            using var compressed = new MemoryStream();
            await using (var writer = new ZstdStream(compressed, options, leaveOpen: true))
            {
                var at = 0;
                while (at < data.Length)
                {
                    var take = Math.Min(data.Length - at, random.Next(5) == 0 ? random.Next(200_000) : random.Next(70));
                    if (asynchronous)
                    {
                        await writer.WriteAsync(data.AsMemory(at, take), cancel);
                    }
                    else
                    {
                        Put(writer, data.AsSpan(at, take));
                    }

                    at += take;
                    if (random.Next(200) == 0)
                    {
                        await writer.FlushAsync(cancel);
                    }
                }
            }

            Assert.Equal(data, Zstd.Decompress(compressed.ToArray()));

            compressed.Position = 0;
            using var source = new TrickleStream(compressed, seed);
            await using var reader = new ZstdStream(source, CompressionMode.Decompress);
            using var back = new MemoryStream();
            var buffer = new byte[200_000];
            int read;
            do
            {
                var want = random.Next(5) == 0 ? buffer.Length : 1 + random.Next(data.Length > 10_000 ? 5000 : 7);
                read = asynchronous ? await reader.ReadAsync(buffer.AsMemory(0, want), cancel) : Get(reader, buffer.AsSpan(0, want));
                Put(back, buffer.AsSpan(0, read));
            }
            while (read > 0);

            Assert.Equal(data, back.ToArray());
        }
    }

    // The synchronous half of the test above.
    private static void Put(Stream stream, ReadOnlySpan<byte> data) => stream.Write(data);

    private static int Get(Stream stream, Span<byte> buffer) => stream.Read(buffer);

    // With a checksum on, damaged input is an exception or, when the damage changed nothing that matters, the data.
    [Fact]
    public void DamagedInputIsNeverTakenForRightData()
    {
        var data = Data(new Random(1), 300_000);
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Checksum = true });
        var sized = compressor.Compress(data);
        using var buffer = new MemoryStream();
        using (var writer = new ZstdStream(buffer, new ZstdCompressionOptions { Checksum = true }, leaveOpen: true))
        {
            writer.Write(data);
        }

        var unsized = buffer.ToArray();
        using var decompressor = new ZstdDecompressor();
        var destination = new byte[data.Length];

        for (var seed = 0; seed < 3000; seed++)
        {
            var random = new Random(seed);
            var bad = (byte[])(seed % 2 == 0 ? sized : unsized).Clone();

            // Half of the damage goes into the headers at the start, where one bit changes the most.
            var at = random.Next(random.Next(2) == 0 ? 16 : bad.Length);
            switch (random.Next(3))
            {
                case 0:
                    bad[at] ^= (byte)(1 << random.Next(8));
                    break;
                case 1:
                    random.NextBytes(bad.AsSpan(at, Math.Min(bad.Length - at, 1 + random.Next(64))));
                    break;
                default:
                    bad = [.. bad.AsSpan(0, at), .. bad.AsSpan(Math.Min(bad.Length, at + 1 + random.Next(1000)))];
                    break;
            }

            // Cut to nothing, a stream reads an empty one, as GZipStream does.
            if (bad.Length == 0)
            {
                continue;
            }

            AssertDataOrException(data, () => decompressor.Decompress(bad, 4 * data.Length));
            AssertDataOrException(data, () => destination.AsSpan(0, decompressor.Decompress(bad.AsSpan(), destination)).ToArray());
            AssertDataOrException(data, () => ReadAll(bad));
        }
    }

    [Fact]
    public void EveryCutOfAFrameIsAnException()
    {
        var data = Data(new Random(2), 5000);
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Checksum = true });
        var frame = compressor.Compress(data);
        for (var length = 1; length < frame.Length; length++)
        {
            var cut = frame[..length];
            Assert.Throws<ZstdException>(() => Zstd.Decompress(cut));
            Assert.Throws<ZstdException>(() => Zstd.Decompress(cut, new byte[data.Length]));
            Assert.Throws<ZstdException>(() => ReadAll(cut));
        }
    }

    // A skippable frame: its magic number, the length of what it holds, and that.
    [Fact]
    public void SkippableFramesArePassedOver()
    {
        var data = Data(new Random(3), 10_000);
        var frame = Zstd.Compress(data);
        byte[] skippable = [0x50, 0x2A, 0x4D, 0x18, 3, 0, 0, 0, 1, 2, 3];
        byte[] mixed = [.. skippable, .. frame, .. skippable, .. frame, .. skippable];
        byte[] twice = [.. data, .. data];

        Assert.Equal(0, Zstd.GetFrameContentLength(skippable));
        Assert.Empty(Zstd.Decompress(skippable));
        Assert.Equal(twice, Zstd.Decompress(mixed));
        var destination = new byte[twice.Length];
        Assert.Equal(twice.Length, Zstd.Decompress(mixed, destination));
        Assert.Equal(twice, destination);
        Assert.Equal(twice, ReadAll(mixed));
        Assert.Throws<ZstdException>(() => Zstd.Decompress(skippable.AsSpan(0, 9)));
        Assert.Throws<ZstdException>(() => ReadAll(skippable[..9]));
    }

    private static byte[] ReadAll(byte[] compressed)
    {
        using var reader = new ZstdStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var back = new MemoryStream();
        reader.CopyTo(back);
        return back.ToArray();
    }

    private static void AssertDataOrException(byte[] data, Func<byte[]> decompress)
    {
        byte[] back;
        try
        {
            back = decompress();
        }
        catch (ZstdException)
        {
            return;
        }

        Assert.Equal(data, back);
    }

    // Gives what it holds a few bytes at a time, as a connection does.
    private sealed class TrickleStream(Stream source, int seed) : Stream
    {
        private readonly Random _random = new(seed);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
            => source.Read(buffer, offset, Math.Min(count, 1 + _random.Next(_random.Next(10) == 0 ? 100_000 : 500)));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

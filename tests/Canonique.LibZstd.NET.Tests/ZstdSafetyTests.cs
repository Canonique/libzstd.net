// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Canonique.LibZstd;
using Xunit;

namespace Canonique.LibZstd.Tests;

public sealed class ZstdSafetyTests
{
    private static byte[] Random(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    // A frame written by a stream, which does not say its size, so decompression has to grow its output.
    private static byte[] Unsized(byte[] data, bool checksum = false)
    {
        using var buffer = new MemoryStream();
        using (var stream = new ZstdStream(buffer, new ZstdCompressionOptions { Checksum = checksum }, leaveOpen: true))
        {
            stream.Write(data);
        }

        return buffer.ToArray();
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(100, 0)]
    [InlineData(100, 99)]
    [InlineData(5000, 4096)]
    public void MaxLengthIsNeverExceeded(int length, int maxLength)
    {
        var frame = Unsized(new byte[length]);
        var error = Assert.Throws<ZstdException>(() => Zstd.Decompress(frame, maxLength));
        Assert.Equal(ZstdErrorCode.DestinationSizeTooSmall, error.ErrorCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(4096)]
    [InlineData(131072)]
    [InlineData(262145)]
    public void ExactlyMaxLengthIsAccepted(int length)
    {
        var data = Random(length, length);
        foreach (var checksum in new[] { false, true })
        {
            Assert.Equal(data, Zstd.Decompress(Unsized(data, checksum), length));
            Assert.Equal(data, Zstd.Decompress(Unsized(data, checksum).Concat(Unsized([], checksum)).ToArray(), length));
        }
    }

    // Losing one write of the compressed data must not end in a frame that reads as whole but misses a part.
    [Fact]
    public void AFailedWriteNeverLeavesAWholeFrame()
    {
        var data = Random(1 << 20, 3);
        using var target = new FaultyStream(failingWrite: 3);
        var stream = new ZstdStream(target, CompressionMode.Compress, leaveOpen: true);
        Assert.Throws<IOException>(() =>
        {
            for (var at = 0; at < data.Length; at += 65536)
            {
                stream.Write(data.AsSpan(at, 65536));
            }
        });
        Assert.Throws<IOException>(() => stream.Write(data));
        Assert.Throws<IOException>(stream.Flush);
        stream.Dispose();
        Assert.Throws<ZstdException>(() => Zstd.Decompress(target.Written.ToArray()));
    }

    // The base stream took every write and then said that it could not pass them on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFailedFlushOfTheBaseStreamNeverLeavesAWholeFrame(bool asynchronous)
    {
        using var target = new FaultyStream(failingWrite: 0) { FailsToFlush = true };
        var stream = new ZstdStream(target, CompressionMode.Compress, leaveOpen: true);
        await stream.WriteAsync(Random(1000, 13), CancellationToken.None);
        if (asynchronous)
        {
            await Assert.ThrowsAsync<IOException>(() => stream.FlushAsync(CancellationToken.None));
        }
        else
        {
            Assert.Throws<IOException>(stream.Flush);
        }

        target.FailsToFlush = false;
        Assert.Throws<IOException>(() => stream.WriteByte(1));
        await stream.DisposeAsync();
        Assert.Throws<ZstdException>(() => Zstd.Decompress(target.Written.ToArray()));
    }

    [Fact]
    public async Task ACanceledWriteTakesNothing()
    {
        var data = Random(1000, 4);
        using var target = new MemoryStream();
        await using (var stream = new ZstdStream(target, CompressionMode.Compress, leaveOpen: true))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stream.WriteAsync(data, new CancellationToken(canceled: true)).AsTask());
            await stream.WriteAsync(data);
        }

        Assert.Equal(data, Zstd.Decompress(target.ToArray()));
    }

    [Fact]
    public async Task AStreamRefusesASecondOperationAtOnce()
    {
        using var target = new GatedStream();
        var stream = new ZstdStream(target, CompressionMode.Compress, leaveOpen: true);
        var first = Task.Run(() => stream.Write(Random(1 << 20, 5)));
        target.Entered.Wait();
        Assert.Throws<InvalidOperationException>(() => stream.Write(new byte[10]));
        Assert.Throws<InvalidOperationException>(stream.Flush);
        target.Release.Set();
        await first;
        await stream.DisposeAsync();
    }

    [Fact]
    public async Task DisposingDuringAWriteEndsNoFrame()
    {
        using var target = new GatedStream();
        using var stream = new ZstdStream(target, CompressionMode.Compress, leaveOpen: true);
        var first = Task.Run(() => stream.Write(Random(1 << 20, 6)));
        target.Entered.Wait();
        // Dispose itself, not DisposeAsync: it is the synchronous one that would compress on this thread at once.
        await Task.Run(() => stream.Dispose());
        target.Release.Set();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => first);
        Assert.Throws<ZstdException>(() => Zstd.Decompress(target.Written.ToArray()));
    }

    [Fact]
    public void AnEmptyInputIsNotAFrame()
    {
        Assert.Throws<ZstdException>(() => Zstd.Decompress(ReadOnlySpan<byte>.Empty));
        Assert.Throws<ZstdException>(() => Zstd.Decompress(ReadOnlySpan<byte>.Empty, new byte[10]));
    }

    [Fact]
    public void ACutHeaderIsReportedAsCut()
    {
        var frame = Zstd.Compress(new byte[1000]);
        for (var length = 1; length < 6; length++)
        {
            var cut = frame[..length];
            Assert.Equal(ZstdErrorCode.SourceSizeWrong, Assert.Throws<ZstdException>(() => Zstd.Decompress(cut)).ErrorCode);
        }
    }

    [Fact]
    public void AStreamThatFailedStaysFailed()
    {
        var frame = Unsized(Random(300_000, 8), checksum: true);
        frame[^1] ^= 0xFF;
        var two = frame.Concat(Unsized(Random(100, 9))).ToArray();
        using var reader = new ZstdStream(new MemoryStream(two), CompressionMode.Decompress);
        var buffer = new byte[1000];
        var first = Assert.Throws<ZstdException>(() => Drain(reader, buffer));
        Assert.Equal(ZstdErrorCode.ChecksumWrong, first.ErrorCode);
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(ZstdErrorCode.ChecksumWrong, Assert.Throws<ZstdException>(() => reader.Read(buffer)).ErrorCode);
        }
    }


    [Fact]
    public void WrongArgumentsSayWhichAreWrong()
    {
        Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressor(Zstd.MaxLevel + 1)).ParamName);
        Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => Zstd.Compress(new byte[1], Zstd.MinLevel - 1)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressionOptions { Level = Zstd.MaxLevel + 1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressionOptions { Workers = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressionOptions { Workers = 100_000 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressionOptions { WindowLog = 9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdDecompressionOptions { MaxWindowLog = 9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdDecompressionOptions { MaxWindowLog = 99 });
        Assert.Throws<ArgumentOutOfRangeException>(() => Zstd.Decompress(new byte[1], -1));
        Assert.Throws<ArgumentNullException>(() => Zstd.Compress((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Zstd.Compress(new byte[1], (byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Zstd.Decompress(new byte[1], (byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Zstd.GetFrameContentLength(null!));
        Assert.Throws<ArgumentNullException>(() => new ZstdDecompressor((ZstdDictionary)null!));
        Assert.Throws<ArgumentException>(() => new ZstdDictionary(ReadOnlySpan<byte>.Empty));
        Assert.Throws<ArgumentException>(() => new ZstdDictionary(Array.Empty<byte>()));
        Assert.Throws<ArgumentException>(() => ZstdDictionary.Train(Array.Empty<byte[]>()));
        Assert.Throws<ZstdException>(() => ZstdDictionary.Train(new byte[20][].Select(_ => Array.Empty<byte>())));
    }

    [Fact]
    public void NoRoomAndABrokenDictionaryAreSaid()
    {
        using var compressor = new ZstdCompressor();
        Assert.False(compressor.TryCompress(new byte[100], Array.Empty<byte>(), out var written));
        Assert.Equal(0, written);
        Assert.Equal(ZstdErrorCode.DestinationSizeTooSmall, Assert.Throws<ZstdException>(() => compressor.Compress(new byte[100], Array.Empty<byte>())).ErrorCode);
        Assert.Throws<ZstdException>(() => Zstd.Decompress(Zstd.Compress(new byte[100]), Array.Empty<byte>()));

        // A trained dictionary's magic number, then nothing that makes sense.
        byte[] broken = [0x37, 0xA4, 0x30, 0xEC, .. Enumerable.Repeat((byte)0xFF, 100)];
        using var dictionary = new ZstdDictionary(broken);
        var compressing = Assert.Throws<ZstdException>(() => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary }));
        Assert.Equal(ZstdErrorCode.DictionaryCorrupted, compressing.ErrorCode);
        Assert.Equal(ZstdErrorCode.DictionaryCorrupted, Assert.Throws<ZstdException>(() => new ZstdDecompressor(dictionary)).ErrorCode);
    }

    [Fact]
    public void OneDictionaryServesManyThreads()
    {
        using var dictionary = new ZstdDictionary("shared words shared words"u8);
        var data = "shared words and more shared words"u8.ToArray();
        Parallel.For(0, 64, _ =>
        {
            using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
            using var decompressor = new ZstdDecompressor(dictionary);
            Assert.Equal(data, decompressor.Decompress(compressor.Compress(data)));
        });
    }

    [Fact]
    public void TheFirstFramesContentLengthIsRead()
    {
        var frame = Zstd.Compress(new byte[1000]);
        Assert.Equal(1000, Zstd.GetFrameContentLength(frame.AsSpan(0, 8)));
        Assert.Equal(1000, Zstd.GetFrameContentLength(frame.Concat(frame).ToArray()));
        Assert.Equal(-1, Zstd.GetFrameContentLength(Unsized(new byte[1000])));
        Assert.Equal(ZstdErrorCode.PrefixUnknown, Assert.Throws<ZstdException>(() => Zstd.GetFrameContentLength("no"u8)).ErrorCode);
        Assert.Equal(ZstdErrorCode.SourceSizeWrong, Assert.Throws<ZstdException>(() => Zstd.GetFrameContentLength(frame.AsSpan(0, 5))).ErrorCode);
        Assert.Equal(ZstdErrorCode.SourceSizeWrong, Assert.Throws<ZstdException>(() => Zstd.GetFrameContentLength(ReadOnlySpan<byte>.Empty)).ErrorCode);
    }

    [Fact]
    public void TheWindowLimitIsKept()
    {
        var frame = Unsized(Random(300_000, 10));
        using var narrow = new ZstdDecompressor(new ZstdDecompressionOptions { MaxWindowLog = 10 });
        Assert.Equal(ZstdErrorCode.FrameParameterWindowTooLarge, Assert.Throws<ZstdException>(() => narrow.Decompress(frame)).ErrorCode);
        using var reader = new ZstdStream(new MemoryStream(frame), new ZstdDecompressionOptions { MaxWindowLog = 10 });
        Assert.Equal(ZstdErrorCode.FrameParameterWindowTooLarge, Assert.Throws<ZstdException>(() => reader.ReadByte()).ErrorCode);

        // The decompressor is good for the next input after an error.
        var small = Zstd.Compress(Random(500, 11));
        Assert.Equal(Random(500, 11), narrow.Decompress(small));
    }

    // Threads that share a compressor or a decompressor get whole results or a refusal, never a mix of each other's.
    [Fact]
    public void ASharedContextIsRefusedNotCorrupted()
    {
        using var compressor = new ZstdCompressor();
        using var decompressor = new ZstdDecompressor();
        Parallel.For(0, 400, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var data = Random(1000 + (i * 137), i);
            try
            {
                Assert.Equal(data, Zstd.Decompress(compressor.Compress(data)));
                Assert.Equal(data, decompressor.Decompress(Zstd.Compress(data)));
            }
            catch (InvalidOperationException)
            {
            }
        });
    }

    [Fact]
    public void AContextInUseIsNeitherSharedNorFreed()
    {
        var handle = ZstdCompressor.Configure(new ZstdCompressionOptions());
        using (handle.Enter(this))
        {
            Assert.Throws<InvalidOperationException>(() => handle.Enter(this).Dispose());
            handle.Dispose();
            Assert.False(handle.IsReleased);
        }

        Assert.True(handle.IsReleased);
        Assert.Throws<ObjectDisposedException>(() => handle.Enter(this).Dispose());
    }

    [Fact]
    public void DisposedObjectsSaySo()
    {
        var compressor = new ZstdCompressor();
        var decompressor = new ZstdDecompressor();
        var writer = new ZstdStream(new MemoryStream(), CompressionMode.Compress);
        var reader = new ZstdStream(new MemoryStream(), CompressionMode.Decompress);
        compressor.Dispose();
        compressor.Dispose();
        decompressor.Dispose();
        decompressor.Dispose();
        writer.Dispose();
        writer.Dispose();
        reader.Dispose();
        Assert.Throws<ObjectDisposedException>(() => compressor.Compress(new byte[1]));
        Assert.Throws<ObjectDisposedException>(() => compressor.TryCompress(new byte[1], new byte[100], out _));
        Assert.Throws<ObjectDisposedException>(() => decompressor.Decompress(new byte[1]));
        Assert.Throws<ObjectDisposedException>(() => decompressor.Decompress(new byte[1], new byte[1]));
        Assert.Throws<ObjectDisposedException>(() => writer.Write(new byte[1]));
        Assert.Throws<ObjectDisposedException>(writer.Flush);
        Assert.Throws<ObjectDisposedException>(() => reader.ReadByte());
    }

    [Fact]
    [SuppressMessage("Major Code Smell", "S1215:\"GC.Collect\" should not be called", Justification = "The test is about what a finalizer frees, so it needs one to run.")]
    public void ADictionaryIsFreedWithTheForgottenCompressorThatUsedIt()
    {
        var dictionary = new ZstdDictionary("shared words shared words"u8);
        var digested = dictionary.CompressionHandle;
        CompressAndForget(dictionary);
        dictionary.Dispose();
        for (var i = 0; i < 10 && !digested.IsReleased; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.True(digested.IsReleased);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The test is about a compressor nobody disposes.")]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CompressAndForget(ZstdDictionary dictionary)
        => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary }).Compress("shared words"u8);

    [Fact]
    public async Task ACanceledReadOrFlushLeavesTheStreamAsItWas()
    {
        var canceled = new CancellationToken(canceled: true);
        using var reader = new ZstdStream(new MemoryStream(Zstd.Compress(Random(1000, 12))), CompressionMode.Decompress);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadAsync(new byte[10], canceled).AsTask());
        var back = new byte[1000];
        await reader.ReadExactlyAsync(back, CancellationToken.None);
        Assert.Equal(Random(1000, 12), back);

        using var target = new MemoryStream();
        await using var writer = new ZstdStream(target, CompressionMode.Compress);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.FlushAsync(canceled));
        await writer.WriteAsync(back, CancellationToken.None);
        await writer.FlushAsync(CancellationToken.None);
    }

    // VB must reach all of the safe package, and no user of it needs the package below.
    [Fact]
    public void TheApiShowsNothingOfTheInvokePackageAndHasNoPointers()
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var types = typeof(Zstd).Assembly.GetExportedTypes();
        var shown = types.SelectMany(type => type.GetMethods(Declared).SelectMany(method => method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType))
            .Concat(type.GetConstructors(Declared).SelectMany(constructor => constructor.GetParameters().Select(p => p.ParameterType)))
            .Concat(type.GetFields(Declared).Select(field => field.FieldType))
            .Append(type.BaseType ?? typeof(object)));
        Assert.DoesNotContain(shown, type => type.IsPointer || string.Equals(type.Namespace, "Canonique.InvokeLibZstd", StringComparison.Ordinal));

        // Beside every method that takes a span there is one that takes arrays.
        foreach (var type in types)
        {
            var methods = type.GetMethods(Declared);
            foreach (var method in methods.Where(m => m.GetParameters().Any(p => p.ParameterType.IsByRefLike)))
            {
                var arrays = method.GetParameters().Select(p => p.ParameterType == typeof(ReadOnlySpan<byte>) || p.ParameterType == typeof(Span<byte>) ? typeof(byte[]) : p.ParameterType);
                if (type != typeof(ZstdStream))
                {
                    Assert.True(methods.Any(m => string.Equals(m.Name, method.Name, StringComparison.Ordinal) && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(arrays)), $"{type.Name}.{method}");
                }
            }
        }
    }

    private static void Drain(Stream reader, byte[] buffer)
    {
        while (reader.Read(buffer) > 0)
        {
        }
    }

    // A stream that fails one of its writes and takes all the others, as a connection with a passing error might.
    private sealed class FaultyStream(int failingWrite) : MemoryWriter
    {
        private int _writes;

        public bool FailsToFlush { get; set; }

        public override void Flush()
        {
            if (FailsToFlush)
            {
                throw new IOException("the flush failed");
            }
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (++_writes == failingWrite)
            {
                throw new IOException("the write failed");
            }

            base.Write(buffer);
        }
    }

    // A stream whose first write waits, so a test can act while the writer is inside an operation.
    private sealed class GatedStream : MemoryWriter
    {
        private int _writes;

        public ManualResetEventSlim Entered { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (Interlocked.Increment(ref _writes) == 1)
            {
                Entered.Set();
                Release.Wait();
            }

            base.Write(buffer);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Entered.Dispose();
                Release.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private class MemoryWriter : Stream
    {
        public MemoryStream Written { get; } = new();

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(ReadOnlySpan<byte> buffer) => Written.Write(buffer);

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Written.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}

// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Progmasoft.InvokeLibZstd;
using Lib = Progmasoft.InvokeLibZstd.LibZstd;

namespace Progmasoft.LibZstd;

/// <summary>
/// Compresses what is written to it into another stream, or decompresses what it reads from another stream, as
/// <see cref="BrotliStream"/> and <see cref="GZipStream"/> do. A compressing stream ends its frame when disposed.
/// </summary>
public sealed class ZstdStream : Stream
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly CompressionHandle? _compression;
    private readonly DecompressionHandle? _decompression;

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Borrowed handle reference-counted via DangerousAddRef and DangerousRelease, owned by ZstdDictionary.")]
    private readonly SafeHandle? _dictionary;
    private bool _dictionaryRef;
    private byte[]? _buffer;
    private int _bufferStart;
    private int _bufferEnd;
    private nuint _frameLeft;
    private bool _readAny;
    private bool _disposed;

    /// <summary>Compresses into, or decompresses from, <paramref name="stream"/>.</summary>
    /// <param name="stream">The stream of compressed data.</param>
    /// <param name="mode">Whether to compress or to decompress.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    public ZstdStream(Stream stream, CompressionMode mode, bool leaveOpen = false)
        : this(stream, mode, mode == CompressionMode.Compress ? new ZstdCompressionOptions() : null, null, 0, leaveOpen)
    {
    }

    /// <summary>Compresses into <paramref name="stream"/> with options.</summary>
    /// <param name="stream">The stream to write the compressed data to.</param>
    /// <param name="options">How to compress.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    public ZstdStream(Stream stream, ZstdCompressionOptions options, bool leaveOpen = false)
        : this(stream, CompressionMode.Compress, options ?? throw new ArgumentNullException(nameof(options)), null, 0, leaveOpen)
    {
    }

    /// <summary>Decompresses from <paramref name="stream"/>, with a dictionary or a window limit.</summary>
    /// <param name="stream">The stream to read the compressed data from.</param>
    /// <param name="dictionary">The dictionary the frames were compressed with, if any.</param>
    /// <param name="maxWindowLog">The binary logarithm of the largest window a frame may need; 0 for libzstd's default.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    public ZstdStream(Stream stream, ZstdDictionary? dictionary, int maxWindowLog = 0, bool leaveOpen = false)
        : this(stream, CompressionMode.Decompress, null, dictionary, maxWindowLog, leaveOpen)
    {
    }

    private ZstdStream(Stream stream, CompressionMode mode, ZstdCompressionOptions? options, ZstdDictionary? dictionary, int maxWindowLog, bool leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
        _leaveOpen = leaveOpen;
        if (mode == CompressionMode.Compress)
        {
            if (!stream.CanWrite)
            {
                throw new ArgumentException("The stream cannot be written to.", nameof(stream));
            }

            _compression = ZstdCompressor.Configure(options!);
            if (options!.Dictionary is not null)
            {
                _dictionary = ZstdCompressor.Attach(_compression, options.Dictionary, ref _dictionaryRef);
            }

            _buffer = ArrayPool<byte>.Shared.Rent((int)Lib.ZSTD_CStreamOutSize());
        }
        else if (mode == CompressionMode.Decompress)
        {
            if (!stream.CanRead)
            {
                throw new ArgumentException("The stream cannot be read from.", nameof(stream));
            }

            _decompression = ZstdDecompressor.Configure(maxWindowLog);
            if (dictionary is not null)
            {
                _dictionary = ZstdDecompressor.Attach(_decompression, dictionary, ref _dictionaryRef);
            }

            _buffer = ArrayPool<byte>.Shared.Rent((int)Lib.ZSTD_DStreamInSize());
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "The mode is neither Compress nor Decompress.");
        }
    }

    /// <summary>The stream of compressed data.</summary>
    public Stream BaseStream => _stream;

    /// <inheritdoc/>
    public override bool CanRead => !_disposed && _decompression is not null;

    /// <inheritdoc/>
    public override bool CanWrite => !_disposed && _compression is not null;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        EnsureReadable();
        while (true)
        {
            if (TryDecompress(buffer, out var produced))
            {
                return produced;
            }

            if (_bufferStart == _bufferEnd && !Fill(_stream.Read(_buffer!, 0, _buffer!.Length)))
            {
                return 0;
            }
        }
    }

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        EnsureReadable();
        while (true)
        {
            if (TryDecompress(buffer.Span, out var produced))
            {
                return produced;
            }

            if (_bufferStart == _bufferEnd && !Fill(await _stream.ReadAsync(_buffer.AsMemory(), cancellationToken).ConfigureAwait(false)))
            {
                return 0;
            }
        }
    }

    /// <inheritdoc/>
    public override int ReadByte()
    {
        Span<byte> one = stackalloc byte[1];
        return Read(one) == 0 ? -1 : one[0];
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        EnsureWritable();
        var consumed = 0;
        do
        {
            Compress(buffer[consumed..], ZSTD_EndDirective.ZSTD_e_continue, out var taken, out var produced);
            consumed += taken;
            _stream.Write(_buffer!, 0, produced);
        }
        while (consumed < buffer.Length);
    }

    /// <inheritdoc/>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <inheritdoc/>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        EnsureWritable();
        var consumed = 0;
        do
        {
            Compress(buffer.Span[consumed..], ZSTD_EndDirective.ZSTD_e_continue, out var taken, out var produced);
            consumed += taken;
            await _stream.WriteAsync(_buffer.AsMemory(0, produced), cancellationToken).ConfigureAwait(false);
        }
        while (consumed < buffer.Length);
    }

    /// <inheritdoc/>
    public override void WriteByte(byte value) => Write([value]);

    /// <summary>Writes out what is buffered as a complete block, so the reader can decompress everything written so far.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_compression is not null)
        {
            Drain(ZSTD_EndDirective.ZSTD_e_flush);
            _stream.Flush();
        }
    }

    /// <inheritdoc/>
    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_compression is not null)
        {
            await DrainAsync(ZSTD_EndDirective.ZSTD_e_flush, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (disposing && _compression is not null)
            {
                Drain(ZSTD_EndDirective.ZSTD_e_end);
                _stream.Flush();
            }
        }
        finally
        {
            _disposed = true;
            if (disposing)
            {
                Release();
                if (!_leaveOpen)
                {
                    _stream.Dispose();
                }
            }

            base.Dispose(disposing);
        }
    }

    /// <inheritdoc/>
    public override async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            try
            {
                if (_compression is not null)
                {
                    await DrainAsync(ZSTD_EndDirective.ZSTD_e_end, CancellationToken.None).ConfigureAwait(false);
                    await _stream.FlushAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                _disposed = true;
                Release();
                if (!_leaveOpen)
                {
                    await _stream.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        await base.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    private void Release()
    {
        _compression?.Dispose();
        _decompression?.Dispose();
        if (_dictionaryRef)
        {
            _dictionaryRef = false;
            _dictionary!.DangerousRelease();
        }

        if (_buffer is not null)
        {
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = null;
        }
    }

    private void EnsureReadable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_decompression is null)
        {
            throw new NotSupportedException("A compressing stream cannot be read from.");
        }
    }

    private void EnsureWritable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_compression is null)
        {
            throw new NotSupportedException("A decompressing stream cannot be written to.");
        }
    }

    // Takes what the base stream gave; false at its end, after checking the last frame ended.
    private bool Fill(int read)
    {
        if (read == 0)
        {
            if (_readAny && _frameLeft != 0)
            {
                throw Native.Truncated();
            }

            return false;
        }

        _readAny = true;
        _bufferStart = 0;
        _bufferEnd = read;
        return true;
    }

    // Decompresses buffered input into destination; true when it produced bytes, or when destination is empty.
    private unsafe bool TryDecompress(Span<byte> destination, out int produced)
    {
        produced = 0;
        if (destination.IsEmpty)
        {
            return true;
        }

        if (_bufferStart == _bufferEnd && _frameLeft == 0)
        {
            return false;
        }

        fixed (byte* src = _buffer)
        fixed (byte* dst = destination)
        {
            var input = new ZSTD_inBuffer { src = src + _bufferStart, size = (nuint)(_bufferEnd - _bufferStart) };
            var output = new ZSTD_outBuffer { dst = dst, size = (nuint)destination.Length };
            _frameLeft = Native.Check(Lib.ZSTD_decompressStream((ZSTD_DStream*)_decompression!.Pointer, &output, &input));
            _bufferStart += (int)input.pos;
            produced = (int)output.pos;
        }

        return produced > 0;
    }

    // Compresses source into the buffer; how much it took and how much it wrote.
    private unsafe nuint Compress(ReadOnlySpan<byte> source, ZSTD_EndDirective directive, out int taken, out int produced)
    {
        fixed (byte* src = source)
        fixed (byte* dst = _buffer)
        {
            var input = new ZSTD_inBuffer { src = src, size = (nuint)source.Length };
            var output = new ZSTD_outBuffer { dst = dst, size = (nuint)_buffer!.Length };
            var left = Native.Check(Lib.ZSTD_compressStream2(_compression!.Pointer, &output, &input, directive));
            taken = (int)input.pos;
            produced = (int)output.pos;
            return left;
        }
    }

    private void Drain(ZSTD_EndDirective directive)
    {
        nuint left;
        do
        {
            left = Compress(default, directive, out _, out var produced);
            _stream.Write(_buffer!, 0, produced);
        }
        while (left != 0);
    }

    private async Task DrainAsync(ZSTD_EndDirective directive, CancellationToken cancellationToken)
    {
        nuint left;
        do
        {
            left = Compress(default, directive, out _, out var produced);
            await _stream.WriteAsync(_buffer.AsMemory(0, produced), cancellationToken).ConfigureAwait(false);
        }
        while (left != 0);
    }
}

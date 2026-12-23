// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>
/// Compresses what is written to it into another stream, or decompresses what it reads from another stream, as
/// <see cref="BrotliStream"/> and <see cref="GZipStream"/> do.
/// </summary>
/// <remarks>
/// <para>A compressing stream told the length of its content writes it into the frame header; then disposing it after
/// fewer bytes is a <see cref="ZstdException"/>, and so is writing more. When something else ends the writing early
/// inside a <c>using</c> block, such as a source that fails or is canceled, that exception of the disposal takes the place
/// of the first one: catch the first inside the block, or do not tell the length, if the caller has to see it.</para>
/// <para>A compressing stream ends its frame when disposed. Once a write or a flush fails or is canceled, part of the
/// compressed data may be lost, so every later write and flush is an <see cref="IOException"/> and the frame is never
/// ended: a reader sees cut input, not data with a gap.</para>
/// <para>A decompressing stream reads frame after frame to the end of the base stream. A frame's checksum is checked at
/// its end, after its data has been returned: read until <c>Read</c> returns 0 before trusting what was read.</para>
/// <para>One read, write or flush runs at a time; a second one is an <see cref="InvalidOperationException"/>.</para>
/// </remarks>
public sealed class ZstdStream : Stream
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly CompressionHandle? _compression;
    private readonly DecompressionHandle? _decompression;
    private readonly long? _contentLength;
    private long _written;
    private byte[]? _buffer;
    private int _bufferStart;
    private int _bufferEnd;
    private nuint _frameLeft;
    private bool _readAny;
    private bool _disposed;
    private int _busy;
    private Exception? _failure;

    /// <summary>Compresses into, or decompresses from, <paramref name="stream"/>.</summary>
    /// <param name="stream">The stream of compressed data.</param>
    /// <param name="mode">Whether to compress or to decompress.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    public ZstdStream(Stream stream, CompressionMode mode, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
        _leaveOpen = leaveOpen;
        switch (mode)
        {
            case CompressionMode.Compress:
                (_compression, _buffer) = OpenToCompress(stream, new ZstdCompressionOptions());
                break;
            case CompressionMode.Decompress:
                (_decompression, _buffer) = OpenToDecompress(stream, new ZstdDecompressionOptions());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "The mode is neither Compress nor Decompress.");
        }
    }

    /// <summary>Compresses into <paramref name="stream"/> with options.</summary>
    /// <param name="stream">The stream to write the compressed data to.</param>
    /// <param name="options">How to compress.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    public ZstdStream(Stream stream, ZstdCompressionOptions options, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(options);
        _stream = stream;
        _leaveOpen = leaveOpen;
        (_compression, _buffer) = OpenToCompress(stream, options);
    }

    /// <summary>
    /// Compresses into <paramref name="stream"/> a content of a known length, which the frame header then says, so a
    /// reader knows it before decompressing and libzstd can fit its window and tables to it.
    /// </summary>
    /// <param name="stream">The stream to write the compressed data to.</param>
    /// <param name="options">How to compress.</param>
    /// <param name="contentLength">The number of bytes that will be written to this stream, neither more nor fewer.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="contentLength"/> is negative.</exception>
    /// <exception cref="ObjectDisposedException">The dictionary is disposed.</exception>
    /// <exception cref="ZstdException">The dictionary is corrupted, or the options cannot be used together.</exception>
    public ZstdStream(Stream stream, ZstdCompressionOptions options, long contentLength, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(contentLength);
        _stream = stream;
        _leaveOpen = leaveOpen;
        _contentLength = contentLength;
        (_compression, _buffer) = OpenToCompress(stream, options);
        Pledge(_compression, contentLength);
    }

    /// <summary>Decompresses from <paramref name="stream"/> with options: a dictionary, or a window limit.</summary>
    /// <param name="stream">The stream to read the compressed data from.</param>
    /// <param name="options">How to decompress.</param>
    /// <param name="leaveOpen">Whether <paramref name="stream"/> stays open when this one is disposed.</param>
    public ZstdStream(Stream stream, ZstdDecompressionOptions options, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(options);
        _stream = stream;
        _leaveOpen = leaveOpen;
        (_decompression, _buffer) = OpenToDecompress(stream, options);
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

    /// <summary>The memory libzstd holds for this stream now, in bytes, without its buffer or a shared dictionary.</summary>
    /// <returns>The bytes.</returns>
    /// <exception cref="InvalidOperationException">A read, write or flush is running.</exception>
    /// <exception cref="ObjectDisposedException">The stream is disposed.</exception>
    public long GetMemoryUsage()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        TakeTurn();
        try
        {
            return MemoryOfContext();
        }
        finally
        {
            Leave();
        }
    }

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
        Enter();
        try
        {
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
        finally
        {
            Leave();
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
        cancellationToken.ThrowIfCancellationRequested();
        Enter();
        try
        {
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
        finally
        {
            Leave();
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
        Enter();
        try
        {
            Count(buffer.Length);
            var consumed = 0;
            do
            {
                Compress(buffer[consumed..], ZSTD_EndDirective.ZSTD_e_continue, out var taken, out var produced);
                consumed += taken;
                Send(produced);
            }
            while (consumed < buffer.Length);
        }
        catch (Exception error)
        {
            _failure = error;
            throw;
        }
        finally
        {
            Leave();
        }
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

        // Before anything is compressed, so a write canceled from the start leaves the stream as it was.
        cancellationToken.ThrowIfCancellationRequested();
        Enter();
        try
        {
            Count(buffer.Length);
            var consumed = 0;
            do
            {
                Compress(buffer.Span[consumed..], ZSTD_EndDirective.ZSTD_e_continue, out var taken, out var produced);
                consumed += taken;
                await SendAsync(produced, cancellationToken).ConfigureAwait(false);
            }
            while (consumed < buffer.Length);
        }
        catch (Exception error)
        {
            _failure = error;
            throw;
        }
        finally
        {
            Leave();
        }
    }

    /// <inheritdoc/>
    public override void WriteByte(byte value) => Write([value]);

    /// <summary>Writes out what is buffered as a complete block, so the reader can decompress everything written so far.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_compression is null)
        {
            return;
        }

        Enter();
        try
        {
            Drain(ZSTD_EndDirective.ZSTD_e_flush);
            _stream.Flush();
        }
        catch (Exception error)
        {
            // What the base stream still held may be gone, though it took every write.
            _failure = error;
            throw;
        }
        finally
        {
            Leave();
        }
    }

    /// <inheritdoc/>
    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_compression is null)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Enter();
        try
        {
            await DrainAsync(ZSTD_EndDirective.ZSTD_e_flush, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            _failure = error;
            throw;
        }
        finally
        {
            Leave();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ZstdException">Fewer bytes were written than the stream was told, so its frame is not ended.</exception>
    protected override void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Taken and never given back. When an operation is still running, its context and buffer are not to be touched:
        // the frame stays unended, the context is freed when the operation lets go, and the buffer goes to the collector.
        var idle = Interlocked.Exchange(ref _busy, 1) == 0;
        try
        {
            if (disposing && idle && _compression is not null && _failure is null)
            {
                CheckAllWritten();
                Drain(ZSTD_EndDirective.ZSTD_e_end);
                _stream.Flush();
            }
        }
        finally
        {
            if (disposing)
            {
                Release(idle);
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
            _disposed = true;
            var idle = Interlocked.Exchange(ref _busy, 1) == 0;
            try
            {
                if (idle && _compression is not null && _failure is null)
                {
                    CheckAllWritten();
                    await DrainAsync(ZSTD_EndDirective.ZSTD_e_end, CancellationToken.None).ConfigureAwait(false);
                    await _stream.FlushAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                Release(idle);
                if (!_leaveOpen)
                {
                    await _stream.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        await base.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    private static (CompressionHandle Context, byte[] Buffer) OpenToCompress(Stream stream, ZstdCompressionOptions options)
    {
        if (!stream.CanWrite)
        {
            throw new ArgumentException("The stream cannot be written to.", nameof(stream));
        }

        var context = ZstdCompressor.Configure(options);
        return (context, ArrayPool<byte>.Shared.Rent((int)Lib.ZSTD_CStreamOutSize()));
    }

    private static (DecompressionHandle Context, byte[] Buffer) OpenToDecompress(Stream stream, ZstdDecompressionOptions options)
    {
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream cannot be read from.", nameof(stream));
        }

        var context = ZstdDecompressor.Configure(options);
        return (context, ArrayPool<byte>.Shared.Rent((int)Lib.ZSTD_DStreamInSize()));
    }

    private static unsafe void Pledge(CompressionHandle context, long contentLength)
        => Native.Check(Lib.ZSTD_CCtx_setPledgedSrcSize(context.Pointer, (ulong)contentLength));

    private unsafe long MemoryOfContext()
    {
        if (_compression is not null)
        {
            using var compressing = _compression.Enter(this);
            return (long)Lib.ZSTD_sizeof_CCtx(_compression.Pointer);
        }

        using var decompressing = _decompression!.Enter(this);
        return (long)Lib.ZSTD_sizeof_DCtx(_decompression.Pointer);
    }

    // libzstd checks the pledged length too, but says only that a size is wrong, and takes a frame with nothing written
    // for one of no content.
    private void Count(int length)
    {
        if (_contentLength is { } declared && length > declared - _written)
        {
            throw new ZstdException(ZstdErrorCode.SourceSizeWrong,
                $"The stream was told {declared} bytes of content, and more were written; its frame is not ended.");
        }

        _written += length;
    }

    private void CheckAllWritten()
    {
        if (_contentLength is { } declared && _written != declared)
        {
            throw new ZstdException(ZstdErrorCode.SourceSizeWrong,
                $"The stream was told {declared} bytes of content and {_written} were written; its frame is not ended.");
        }
    }

    private void Release(bool idle)
    {
        _compression?.Dispose();
        _decompression?.Dispose();
        if (idle && _buffer is not null)
        {
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = null;
        }
    }

    // The buffer and the positions in it are one operation's at a time: two at once would read out of bounds.
    private void TakeTurn()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            throw new InvalidOperationException("The stream is in use; it serves one read, write or flush at a time.");
        }
    }

    private void Enter()
    {
        TakeTurn();

        // Asked here and nowhere before: until now another operation could still have been the one that fails.
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ThrowIfFailed();
        }
        catch
        {
            Leave();
            throw;
        }
    }

    private void Leave() => Volatile.Write(ref _busy, 0);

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

    private void ThrowIfFailed()
    {
        // libzstd's state is undefined after it reports corrupted data, so the same error is all there is to say.
        if (_failure is ZstdException corrupted && _decompression is not null)
        {
            throw new ZstdException(corrupted.ErrorCode, corrupted.Message);
        }

        if (_failure is not null)
        {
            throw new IOException("An earlier write or flush failed, so the compressed stream is incomplete.", _failure);
        }
    }

    // Takes what the base stream gave; false at its end, after checking the last frame ended.
    private bool Fill(int read)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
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

        using var lease = _decompression!.Enter(this);
        fixed (byte* src = _buffer)
        fixed (byte* dst = destination)
        {
            var input = new ZSTD_inBuffer { src = src + _bufferStart, size = (nuint)(_bufferEnd - _bufferStart) };
            var output = new ZSTD_outBuffer { dst = dst, size = (nuint)destination.Length };
            var left = Lib.ZSTD_decompressStream((ZSTD_DStream*)_decompression.Pointer, &output, &input);
            if (Lib.ZSTD_isError(left) != 0)
            {
                var error = Native.Error(left);
                _failure = error;
                throw error;
            }

            _frameLeft = left;
            _bufferStart += (int)input.pos;
            produced = (int)output.pos;
        }

        return produced > 0;
    }

    // Compresses source into the buffer; how much it took, how much it wrote, and what libzstd still holds.
    private unsafe nuint Compress(ReadOnlySpan<byte> source, ZSTD_EndDirective directive, out int taken, out int produced)
    {
        using var lease = _compression!.Enter(this);
        fixed (byte* src = source)
        fixed (byte* dst = _buffer)
        {
            var input = new ZSTD_inBuffer { src = src, size = (nuint)source.Length };
            var output = new ZSTD_outBuffer { dst = dst, size = (nuint)_buffer!.Length };
            var left = Native.Check(Lib.ZSTD_compressStream2(_compression.Pointer, &output, &input, directive));
            taken = (int)input.pos;
            produced = (int)output.pos;
            return left;
        }
    }

    private void Send(int length)
    {
        if (length > 0)
        {
            _stream.Write(_buffer!, 0, length);
        }
    }

    private ValueTask SendAsync(int length, CancellationToken cancellationToken)
        => length > 0 ? _stream.WriteAsync(_buffer.AsMemory(0, length), cancellationToken) : ValueTask.CompletedTask;

    private void Drain(ZSTD_EndDirective directive)
    {
        try
        {
            nuint left;
            do
            {
                left = Compress(default, directive, out _, out var produced);
                Send(produced);
            }
            while (left != 0);
        }
        catch (Exception error)
        {
            _failure = error;
            throw;
        }
    }

    private async Task DrainAsync(ZSTD_EndDirective directive, CancellationToken cancellationToken)
    {
        try
        {
            nuint left;
            do
            {
                left = Compress(default, directive, out _, out var produced);
                await SendAsync(produced, cancellationToken).ConfigureAwait(false);
            }
            while (left != 0);
        }
        catch (Exception error)
        {
            _failure = error;
            throw;
        }
    }
}

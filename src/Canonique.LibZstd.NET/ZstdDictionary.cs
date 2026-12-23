// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>
/// A zstd dictionary, digested once for compression at one level and for decompression, so many small inputs that
/// look alike compress far better. Dispose it after every compressor, decompressor and stream that uses it; they keep
/// it alive while they do. One dictionary may serve compressors, decompressors and streams on several threads at once.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Standard Zstandard compression dictionary terminology.")]
public sealed unsafe class ZstdDictionary : IDisposable
{
    /// <summary>The size <c>Train</c> makes by default: 110 KiB, as zstd's tool does.</summary>
    public const int DefaultMaxSize = 112640;

    // The most a dictionary's header takes, ZDICT_finalizeDictionary's limit, and the padding of very short content.
    private const int HeaderRoom = 256 + 8;

    private readonly Lock _gate = new();
    private readonly byte[] _data;
    private CompressionDictionaryHandle? _compression;
    private DecompressionDictionaryHandle? _decompression;
    private bool _disposed;

    /// <summary>Loads a dictionary, copied: a trained one, or raw content to refer back to.</summary>
    /// <param name="data">The dictionary.</param>
    /// <param name="level">The compression level it is digested for.</param>
    /// <exception cref="ArgumentException">The dictionary is empty.</exception>
    public ZstdDictionary(ReadOnlySpan<byte> data, int level = Zstd.DefaultLevel)
    {
        Zstd.CheckLevel(level, nameof(level));
        if (data.IsEmpty)
        {
            throw new ArgumentException("The dictionary is empty.", nameof(data));
        }

        _data = data.ToArray();
        Level = level;
        fixed (byte* bytes = _data)
        {
            Id = (long)Lib.ZSTD_getDictID_fromDict(bytes, (nuint)_data.Length);
        }
    }

    /// <summary>Loads a dictionary, copied: a trained one, or raw content to refer back to.</summary>
    /// <param name="data">The dictionary.</param>
    /// <param name="level">The compression level it is digested for.</param>
    /// <exception cref="ArgumentException">The dictionary is empty.</exception>
    public ZstdDictionary(byte[] data, int level = Zstd.DefaultLevel)
        : this(new ReadOnlySpan<byte>(data ?? throw new ArgumentNullException(nameof(data))), level)
    {
    }

    /// <summary>Loads a dictionary, copied, saying how its bytes are to be read.</summary>
    /// <param name="data">The dictionary.</param>
    /// <param name="contentType">What the bytes are.</param>
    /// <param name="level">The compression level it is digested for.</param>
    /// <remarks>
    /// Raw content that starts like a zstd dictionary cannot be shared in digested form: each compressor, decompressor
    /// and stream that uses it digests its own copy.
    /// </remarks>
    /// <exception cref="ArgumentException">The dictionary is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level or the content type is out of range.</exception>
    /// <exception cref="ZstdException">
    /// <paramref name="contentType"/> is <see cref="ZstdDictionaryContentType.FullDictionary"/> and the bytes are not a
    /// zstd dictionary, or its header is corrupted.
    /// </exception>
    public ZstdDictionary(ReadOnlySpan<byte> data, ZstdDictionaryContentType contentType, int level = Zstd.DefaultLevel)
        : this(data, level)
    {
        if (!Enum.IsDefined(contentType))
        {
            throw new ArgumentOutOfRangeException(nameof(contentType), contentType, "There is no such content type.");
        }

        ContentType = contentType;
        if (contentType == ZstdDictionaryContentType.RawContent)
        {
            Id = 0;
        }
        else if (contentType == ZstdDictionaryContentType.FullDictionary && HeaderLength == 0)
        {
            throw new ZstdException(ZstdErrorCode.DictionaryWrong, "The bytes are not a zstd dictionary.");
        }
    }

    /// <inheritdoc cref="ZstdDictionary(ReadOnlySpan{byte}, ZstdDictionaryContentType, int)"/>
    public ZstdDictionary(byte[] data, ZstdDictionaryContentType contentType, int level = Zstd.DefaultLevel)
        : this(new ReadOnlySpan<byte>(data ?? throw new ArgumentNullException(nameof(data))), contentType, level)
    {
    }

    /// <summary>The dictionary's ID, which frames compressed with it carry; 0 for raw content.</summary>
    public long Id { get; }

    /// <summary>How the dictionary's bytes are read.</summary>
    public ZstdDictionaryContentType ContentType { get; }

    /// <summary>The compression level the dictionary is digested for.</summary>
    public int Level { get; }

    /// <summary>The dictionary's bytes.</summary>
    public ReadOnlyMemory<byte> Data => _data;

    /// <summary>
    /// The length of the header of a zstd dictionary: its magic number, ID and tables, after which its content follows.
    /// 0 for raw content, which has none.
    /// </summary>
    /// <exception cref="ZstdException">The dictionary starts as a zstd dictionary and its header is corrupted.</exception>
    public int HeaderLength
    {
        get
        {
            if (ContentType == ZstdDictionaryContentType.RawContent || !StartsAsZstdDictionary)
            {
                return 0;
            }

            fixed (byte* bytes = _data)
            {
                return (int)Native.Check(Lib.ZDICT_getDictHeaderSize(bytes, (nuint)_data.Length));
            }
        }
    }

    /// <summary>
    /// Whether every context has to digest the bytes itself: the shared digested forms read them as
    /// <see cref="ZstdDictionaryContentType.Auto"/> does.
    /// </summary>
    internal bool NeedsOwnCopy => ContentType == ZstdDictionaryContentType.RawContent && StartsAsZstdDictionary;

    // As libzstd tells a zstd dictionary from raw content.
    private bool StartsAsZstdDictionary
        => _data.Length >= 8 && BinaryPrimitives.ReadUInt32LittleEndian(_data) == Lib.ZSTD_MAGIC_DICTIONARY;

    // The digested forms are made on first use, which threads that share a dictionary may reach at once.
    internal CompressionDictionaryHandle CompressionHandle
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _compression ??= new CompressionDictionaryHandle(_data, Level);
            }
        }
    }

    internal DecompressionDictionaryHandle DecompressionHandle
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _decompression ??= new DecompressionDictionaryHandle(_data);
            }
        }
    }

    /// <summary>Trains a dictionary on samples of the data it will compress.</summary>
    /// <param name="samples">The samples; a few hundred or more, each a typical input.</param>
    /// <param name="maxSize">The largest dictionary to make.</param>
    /// <param name="level">The compression level the dictionary is digested for.</param>
    /// <returns>The dictionary.</returns>
    public static ZstdDictionary Train(IEnumerable<byte[]> samples, int maxSize = DefaultMaxSize, int level = Zstd.DefaultLevel)
    {
        ArgumentNullException.ThrowIfNull(samples);
        return Train(Memories(samples), maxSize, level);
    }

    /// <summary>Trains a dictionary on samples of the data it will compress.</summary>
    /// <param name="samples">The samples; a few hundred or more, each a typical input.</param>
    /// <param name="maxSize">The largest dictionary to make.</param>
    /// <param name="level">The compression level the dictionary is digested for.</param>
    /// <returns>The dictionary.</returns>
    public static ZstdDictionary Train(IEnumerable<ReadOnlyMemory<byte>> samples, int maxSize = DefaultMaxSize, int level = Zstd.DefaultLevel)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSize, 256);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxSize, Array.MaxLength);
        Zstd.CheckLevel(level, nameof(level));
        var (joined, sizes) = Join(samples);
        var dictionary = new byte[maxSize];
        nuint size;
        fixed (byte* buffer = dictionary)
        fixed (byte* all = joined)
        fixed (nuint* each = sizes)
        {
            size = Lib.ZDICT_trainFromBuffer(buffer, (nuint)dictionary.Length, all, each, (uint)sizes.Length);
        }

        if (Lib.ZDICT_isError(size) != 0)
        {
            throw new ZstdException(ZstdErrorCode.DictionaryCreationFailed,
                "libzstd could not train a dictionary on these samples; it needs more of them, or more alike.");
        }

        return new ZstdDictionary(dictionary.AsSpan(0, (int)size), level);
    }

    /// <summary>
    /// Makes a zstd dictionary of content the caller chose: the content, after a header with tables of how the samples
    /// compress against it. Where <see cref="Train(IEnumerable{byte[]}, int, int)"/> picks the content from the samples,
    /// this keeps yours.
    /// </summary>
    /// <param name="content">The content; matches near its end are the cheapest, so the likeliest data goes last.</param>
    /// <param name="samples">Samples of the data the dictionary will compress, such as a few hundred typical inputs.</param>
    /// <param name="level">The compression level the tables are made for and the dictionary is digested for.</param>
    /// <param name="id">
    /// The dictionary's ID, up to 4294967295; 0 derives one from the content. IDs below 32768 and from 2147483648 are
    /// reserved for a public registry.
    /// </param>
    /// <returns>The dictionary, the content's length plus its header's.</returns>
    /// <exception cref="ArgumentException">The content is empty or too long, or there are no samples.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level or the ID is out of range.</exception>
    /// <exception cref="ZstdException">libzstd could not make a dictionary of this content and these samples.</exception>
    public static ZstdDictionary FromContent(ReadOnlySpan<byte> content, IEnumerable<ReadOnlyMemory<byte>> samples, int level = Zstd.DefaultLevel, long id = 0)
    {
        ArgumentNullException.ThrowIfNull(samples);
        Zstd.CheckLevel(level, nameof(level));
        ArgumentOutOfRangeException.ThrowIfNegative(id);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(id, uint.MaxValue);
        if (content.IsEmpty || content.Length > Array.MaxLength - HeaderRoom)
        {
            throw new ArgumentException("The content is empty or too long.", nameof(content));
        }

        var (joined, sizes) = Join(samples);
        var dictionary = new byte[content.Length + HeaderRoom];
        var parameters = new ZDICT_params_t { compressionLevel = level, dictID = (uint)id };
        nuint size;
        fixed (byte* buffer = dictionary)
        fixed (byte* given = content)
        fixed (byte* all = joined)
        fixed (nuint* each = sizes)
        {
            size = Lib.ZDICT_finalizeDictionary(buffer, (nuint)dictionary.Length, given, (nuint)content.Length, all, each, (uint)sizes.Length, parameters);
        }

        if (Lib.ZDICT_isError(size) != 0)
        {
            var reason = Marshal.PtrToStringUTF8((nint)Lib.ZDICT_getErrorName(size));
            throw new ZstdException((ZstdErrorCode)Lib.ZSTD_getErrorCode(size), $"libzstd could not make the dictionary: {reason}.");
        }

        return new ZstdDictionary(dictionary.AsSpan(0, (int)size), level);
    }

    /// <inheritdoc cref="FromContent(ReadOnlySpan{byte}, IEnumerable{ReadOnlyMemory{byte}}, int, long)"/>
    public static ZstdDictionary FromContent(byte[] content, IEnumerable<ReadOnlyMemory<byte>> samples, int level = Zstd.DefaultLevel, long id = 0)
    {
        ArgumentNullException.ThrowIfNull(content);
        return FromContent(content.AsSpan(), samples, level, id);
    }

    /// <inheritdoc cref="FromContent(ReadOnlySpan{byte}, IEnumerable{ReadOnlyMemory{byte}}, int, long)"/>
    public static ZstdDictionary FromContent(ReadOnlySpan<byte> content, IEnumerable<byte[]> samples, int level = Zstd.DefaultLevel, long id = 0)
    {
        ArgumentNullException.ThrowIfNull(samples);
        return FromContent(content, Memories(samples), level, id);
    }

    /// <inheritdoc cref="FromContent(ReadOnlySpan{byte}, IEnumerable{ReadOnlyMemory{byte}}, int, long)"/>
    public static ZstdDictionary FromContent(byte[] content, IEnumerable<byte[]> samples, int level = Zstd.DefaultLevel, long id = 0)
    {
        ArgumentNullException.ThrowIfNull(content);
        return FromContent(content.AsSpan(), samples, level, id);
    }

    /// <summary>
    /// The memory libzstd holds for the digested forms made so far, in bytes: one for compression after the first
    /// compressor used it, one for decompression after the first decompressor did. <see cref="Data"/> is not counted.
    /// </summary>
    /// <returns>The bytes; 0 before first use.</returns>
    /// <exception cref="ObjectDisposedException">The dictionary is disposed.</exception>
    public long GetMemoryUsage()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var compression = _compression is null ? 0 : Lib.ZSTD_sizeof_CDict(_compression.Pointer);
            var decompression = _decompression is null ? 0 : Lib.ZSTD_sizeof_DDict(_decompression.Pointer);
            return (long)(compression + decompression);
        }
    }

    /// <summary>Frees the digested dictionaries, once nothing uses them.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _compression?.Dispose();
            _decompression?.Dispose();
        }
    }

    internal void ThrowIfDisposed()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }
    }

    private static IEnumerable<ReadOnlyMemory<byte>> Memories(IEnumerable<byte[]> samples)
        => samples.Select(sample => new ReadOnlyMemory<byte>(sample ?? throw new ArgumentException("A sample is null.", nameof(samples))));

    // The samples one after another, and the length of each, as libzstd's dictionary builder takes them.
    private static (byte[] Joined, nuint[] Sizes) Join(IEnumerable<ReadOnlyMemory<byte>> samples)
    {
        var list = samples.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("There are no samples.", nameof(samples));
        }

        var total = list.Sum(sample => (long)sample.Length);
        if (total > Array.MaxLength)
        {
            throw new ArgumentException("The samples are too long together.", nameof(samples));
        }

        var joined = new byte[total];
        var sizes = new nuint[list.Count];
        var at = 0;
        for (var i = 0; i < list.Count; i++)
        {
            list[i].Span.CopyTo(joined.AsSpan(at));
            sizes[i] = (nuint)list[i].Length;
            at += list[i].Length;
        }

        return (joined, sizes);
    }
}

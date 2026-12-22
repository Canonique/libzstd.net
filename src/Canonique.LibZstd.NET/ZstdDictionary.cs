// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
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

    /// <summary>The dictionary's ID, which frames compressed with it carry; 0 for raw content.</summary>
    public long Id { get; }

    /// <summary>The compression level the dictionary is digested for.</summary>
    public int Level { get; }

    /// <summary>The dictionary's bytes.</summary>
    public ReadOnlyMemory<byte> Data => _data;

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
        return Train(samples.Select(sample => new ReadOnlyMemory<byte>(sample ?? throw new ArgumentException("A sample is null.", nameof(samples)))), maxSize, level);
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

        var dictionary = new byte[maxSize];
        nuint size;
        fixed (byte* buffer = dictionary)
        fixed (byte* all = joined)
        fixed (nuint* each = sizes)
        {
            size = Lib.ZDICT_trainFromBuffer(buffer, (nuint)dictionary.Length, all, each, (uint)list.Count);
        }

        if (Lib.ZDICT_isError(size) != 0)
        {
            throw new ZstdException(ZstdErrorCode.DictionaryCreationFailed,
                "libzstd could not train a dictionary on these samples; it needs more of them, or more alike.");
        }

        return new ZstdDictionary(dictionary.AsSpan(0, (int)size), level);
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
}

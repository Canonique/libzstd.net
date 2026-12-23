// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>How <see cref="ZstdCompressor"/> and a compressing <see cref="ZstdStream"/> compress.</summary>
public sealed class ZstdCompressionOptions
{
    /// <summary>The compression level, from <see cref="Zstd.MinLevel"/> to <see cref="Zstd.MaxLevel"/>; 3 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The level is outside that range.</exception>
    public int Level
    {
        get;
        init
        {
            Zstd.CheckLevel(value, nameof(value));
            field = value;
        }
    } = Zstd.DefaultLevel;

    /// <summary>Whether each frame ends with a checksum of its content, which decompression checks.</summary>
    public bool Checksum { get; init; }

    /// <summary>Threads that compress in the background; 0, the default, compresses on the caller's thread.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative or more than libzstd allows.</exception>
    public int Workers
    {
        get;
        init
        {
            Check(ZSTD_cParameter.ZSTD_c_nbWorkers, value);
            field = value;
        }
    }

    /// <summary>
    /// The binary logarithm of the largest back-reference distance; 0 lets the level choose. Above 27, a frame a stream
    /// writes is only read by a decompressor whose <see cref="ZstdDecompressionOptions.MaxWindowLog"/> allows it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int WindowLog
    {
        get;
        init
        {
            if (value != 0)
            {
                Check(ZSTD_cParameter.ZSTD_c_windowLog, value);
            }

            field = value;
        }
    }

    /// <summary>Whether matches are searched far back, for large inputs with distant repeats.</summary>
    public bool LongDistanceMatching { get; init; }

    /// <summary>The dictionary to compress with; its level then wins over <see cref="Level"/>.</summary>
    public ZstdDictionary? Dictionary { get; init; }

    private static void Check(ZSTD_cParameter parameter, int value)
    {
        var bounds = Lib.ZSTD_cParam_getBounds(parameter);
        Native.Check(bounds.error);
        ArgumentOutOfRangeException.ThrowIfLessThan(value, bounds.lowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, bounds.upperBound);
    }
}

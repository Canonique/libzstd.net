// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>How <see cref="ZstdDecompressor"/> and a decompressing <see cref="ZstdStream"/> decompress.</summary>
public sealed class ZstdDecompressionOptions
{
    /// <summary>The dictionary the frames were compressed with, if any.</summary>
    public ZstdDictionary? Dictionary { get; init; }

    /// <summary>
    /// The binary logarithm of the largest window a frame may need, which bounds the memory decompression takes; 0, the
    /// default, is libzstd's limit, 27 (128 MiB). Output that is decompressed at once, into a destination that holds all
    /// of it, needs no window and is not limited by this.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int MaxWindowLog
    {
        get;
        init
        {
            if (value != 0)
            {
                var bounds = Lib.ZSTD_dParam_getBounds(ZSTD_dParameter.ZSTD_d_windowLogMax);
                Native.Check(bounds.error);
                ArgumentOutOfRangeException.ThrowIfLessThan(value, bounds.lowerBound);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, bounds.upperBound);
            }

            field = value;
        }
    }
}

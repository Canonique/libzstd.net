// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

namespace Canonique.LibZstd;

/// <summary>How <see cref="ZstdCompressor"/> and a compressing <see cref="ZstdStream"/> compress.</summary>
public sealed class ZstdCompressionOptions
{
    /// <summary>The compression level, from <see cref="Zstd.MinLevel"/> to <see cref="Zstd.MaxLevel"/>; 3 by default.</summary>
    public int Level { get; init; } = Zstd.DefaultLevel;

    /// <summary>Whether each frame ends with a checksum of its content, which decompression checks.</summary>
    public bool Checksum { get; init; }

    /// <summary>Threads that compress in the background; 0, the default, compresses on the caller's thread.</summary>
    public int Workers { get; init; }

    /// <summary>The binary logarithm of the largest back-reference distance; 0 lets the level choose.</summary>
    public int WindowLog { get; init; }

    /// <summary>Whether matches are searched far back, for large inputs with distant repeats.</summary>
    public bool LongDistanceMatching { get; init; }

    /// <summary>The dictionary to compress with; its level then wins over <see cref="Level"/>.</summary>
    public ZstdDictionary? Dictionary { get; init; }
}

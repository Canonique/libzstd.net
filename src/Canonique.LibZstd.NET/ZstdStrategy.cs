// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

namespace Canonique.LibZstd;

/// <summary>
/// How matches are searched for, from the fastest to the strongest: libzstd's strategies, whose C names each member says.
/// </summary>
public enum ZstdStrategy
{
    /// <summary>The level chooses.</summary>
    Default = 0,

    /// <summary><c>ZSTD_fast</c>.</summary>
    Fast = 1,

    /// <summary><c>ZSTD_dfast</c>.</summary>
    DoubleFast = 2,

    /// <summary><c>ZSTD_greedy</c>.</summary>
    Greedy = 3,

    /// <summary><c>ZSTD_lazy</c>.</summary>
    Lazy = 4,

    /// <summary><c>ZSTD_lazy2</c>.</summary>
    Lazy2 = 5,

    /// <summary><c>ZSTD_btlazy2</c>.</summary>
    BinaryTreeLazy2 = 6,

    /// <summary><c>ZSTD_btopt</c>.</summary>
    BinaryTreeOptimal = 7,

    /// <summary><c>ZSTD_btultra</c>.</summary>
    BinaryTreeUltra = 8,

    /// <summary><c>ZSTD_btultra2</c>.</summary>
    BinaryTreeUltra2 = 9,
}

// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

namespace Canonique.LibZstd;

/// <summary>How libzstd reads a dictionary's bytes.</summary>
public enum ZstdDictionaryContentType
{
    /// <summary>As a zstd dictionary if they start with its magic number, as raw content otherwise.</summary>
    Auto = 0,

    /// <summary>As raw content to refer back to, even if they start like a zstd dictionary.</summary>
    RawContent = 1,

    /// <summary>As a zstd dictionary; anything else is refused.</summary>
    FullDictionary = 2,
}

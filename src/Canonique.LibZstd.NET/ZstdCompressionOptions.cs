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

    /// <summary>
    /// Whether a frame header says the length of the content, when it is known before compressing; true by default.
    /// Without it <see cref="Zstd.GetFrameContentLength(ReadOnlySpan{byte})"/> is -1.
    /// </summary>
    public bool WriteContentSize { get; init; } = true;

    /// <summary>
    /// Whether a frame header says the ID of the dictionary it was compressed with; true by default. Without it the
    /// reader has to know which dictionary to use.
    /// </summary>
    public bool WriteDictionaryId { get; init; } = true;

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

    /// <summary>
    /// The binary logarithm of the size of the table that finds the first candidate of a match; 0, the default, lets the
    /// level choose. A larger table finds more and takes more memory.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int HashLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_hashLog, value);
    }

    /// <summary>
    /// The binary logarithm of the size of the table that holds further candidates; 0, the default, lets the level
    /// choose. <see cref="ZstdStrategy.Fast"/> has no such table.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int ChainLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_chainLog, value);
    }

    /// <summary>
    /// The binary logarithm of how many candidates are compared for a match; 0, the default, lets the level choose.
    /// <see cref="ZstdStrategy.Fast"/> and <see cref="ZstdStrategy.DoubleFast"/> do not search like that.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int SearchLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_searchLog, value);
    }

    /// <summary>
    /// The shortest match searched for, from 3 to 7; 0, the default, lets the level choose. libzstd takes the nearest
    /// length the strategy supports: 3 only from <see cref="ZstdStrategy.BinaryTreeOptimal"/> on, 7 only for
    /// <see cref="ZstdStrategy.Fast"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int MinMatchLength
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_minMatch, value);
    }

    /// <summary>
    /// What it means depends on the strategy: from <see cref="ZstdStrategy.BinaryTreeOptimal"/> on, the match length
    /// that ends a search; for <see cref="ZstdStrategy.Fast"/>, how far it steps. 0, the default, lets the level choose.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int TargetLength
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_targetLength, value);
    }

    /// <summary>How matches are searched for; <see cref="ZstdStrategy.Default"/> lets the level choose.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a member of <see cref="ZstdStrategy"/>.</exception>
    public ZstdStrategy Strategy
    {
        get;
        init
        {
            CheckUnlessZero(ZSTD_cParameter.ZSTD_c_strategy, (int)value);
            field = value;
        }
    }

    /// <summary>
    /// The length in bytes a compressed block is kept near, so that a reader on a slow link can start sooner; 0, the
    /// default, leaves blocks as long as they come. It costs some ratio.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int TargetCompressedBlockSize
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_targetCBlockSize, value);
    }

    /// <summary>Whether matches are searched far back, for large inputs with distant repeats.</summary>
    public bool LongDistanceMatching { get; init; }

    /// <summary>
    /// The binary logarithm of the size of the long-distance table; 0, the default, lets libzstd choose. This and the
    /// other <c>LongDistance</c> numbers matter only while long-distance matching is on, which libzstd also turns on by
    /// itself for the strongest strategies with a large window.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int LongDistanceHashLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_ldmHashLog, value);
    }

    /// <summary>The shortest long-distance match; 0, the default, lets libzstd choose.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int LongDistanceMinMatchLength
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_ldmMinMatch, value);
    }

    /// <summary>
    /// The binary logarithm of how many entries a bucket of the long-distance table holds; 0, the default, lets libzstd
    /// choose.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int LongDistanceBucketSizeLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_ldmBucketSizeLog, value);
    }

    /// <summary>
    /// The binary logarithm of how many positions pass between two entries of the long-distance table; 0, the default,
    /// lets libzstd choose.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int LongDistanceHashRateLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_ldmHashRateLog, value);
    }

    /// <summary>
    /// The length in bytes of the part of the input one worker takes; 0, the default, lets libzstd choose. It is used
    /// only with <see cref="Workers"/>, and libzstd raises a smaller value to its minimum, 512 KiB.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or more than libzstd allows.</exception>
    public int JobSize
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_jobSize, value);
    }

    /// <summary>
    /// How much of the window a worker's job takes over from the one before, from 1 for none to 9 for all of it; 0, the
    /// default, lets libzstd choose. It is used only with <see cref="Workers"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is neither 0 nor one libzstd allows.</exception>
    public int OverlapLog
    {
        get;
        init => field = CheckUnlessZero(ZSTD_cParameter.ZSTD_c_overlapLog, value);
    }

    /// <summary>
    /// The dictionary to compress with; its level then wins over <see cref="Level"/>. When <see cref="HashLog"/>,
    /// <see cref="ChainLog"/>, <see cref="SearchLog"/>, <see cref="MinMatchLength"/>, <see cref="TargetLength"/> or
    /// <see cref="Strategy"/> is set, each compressor or stream digests the dictionary for itself with them, instead of
    /// sharing the dictionary's digested form, which would not heed them.
    /// </summary>
    public ZstdDictionary? Dictionary { get; init; }

    /// <summary>Whether a number of the match search is set, which a shared digested dictionary would override.</summary>
    internal bool SetsMatchSearch
        => HashLog != 0 || ChainLog != 0 || SearchLog != 0 || MinMatchLength != 0 || TargetLength != 0 || Strategy != ZstdStrategy.Default;

    private static int CheckUnlessZero(ZSTD_cParameter parameter, int value)
    {
        if (value != 0)
        {
            Check(parameter, value);
        }

        return value;
    }

    private static void Check(ZSTD_cParameter parameter, int value)
    {
        var bounds = Lib.ZSTD_cParam_getBounds(parameter);
        Native.Check(bounds.error);
        ArgumentOutOfRangeException.ThrowIfLessThan(value, bounds.lowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, bounds.upperBound);
    }
}

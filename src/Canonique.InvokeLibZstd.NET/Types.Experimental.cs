// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Canonique.InvokeLibZstd;

/// <summary>A set of compression parameters, opaque.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public struct ZSTD_CCtx_params
{
}

/// <summary>A pool of threads for compression contexts, opaque.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public struct ZSTD_threadPool
{
}

/// <summary>One match and the literals before it.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_Sequence
{
    /// <summary>The distance of the match; 0 with a <see cref="matchLength"/> of 0 ends a block.</summary>
    public uint offset;

    /// <summary>The literals before the match.</summary>
    public uint litLength;

    /// <summary>The length of the match.</summary>
    public uint matchLength;

    /// <summary>Which repeated offset <see cref="offset"/> is, from 1 to 3; 0 for none.</summary>
    public uint rep;
}

/// <summary>The compression parameters a level stands for.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_compressionParameters
{
    /// <summary>The binary logarithm of the largest back-reference distance.</summary>
    public uint windowLog;

    /// <summary>The binary logarithm of the size of the multi-probe search table.</summary>
    public uint chainLog;

    /// <summary>The binary logarithm of the size of the initial probe table.</summary>
    public uint hashLog;

    /// <summary>The binary logarithm of the number of searches.</summary>
    public uint searchLog;

    /// <summary>The smallest match length searched for.</summary>
    public uint minMatch;

    /// <summary>The match length that stops the search, or the step of fast.</summary>
    public uint targetLength;

    /// <summary>The search strategy.</summary>
    public ZSTD_strategy strategy;
}

/// <summary>What a frame header and trailer hold.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_frameParameters
{
    /// <summary>1 writes the content size, when it is known.</summary>
    public int contentSizeFlag;

    /// <summary>1 ends the frame with a checksum.</summary>
    public int checksumFlag;

    /// <summary>1 leaves the dictionary ID out.</summary>
    public int noDictIDFlag;
}

/// <summary>Compression and frame parameters.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_parameters
{
    /// <summary>The compression parameters.</summary>
    public ZSTD_compressionParameters cParams;

    /// <summary>The frame parameters.</summary>
    public ZSTD_frameParameters fParams;
}

/// <summary>The frame format.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_format_e
{
    /// <summary>The zstd format.</summary>
    ZSTD_f_zstd1 = 0,

    /// <summary>The zstd format without the magic number; a decompressor has to be told.</summary>
    ZSTD_f_zstd1_magicless = 1,
}

/// <summary>The values of <see cref="ZSTD_dParameter.ZSTD_d_forceIgnoreChecksum"/>.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_forceIgnoreChecksum_e
{
    /// <summary>A wrong checksum is an error.</summary>
    ZSTD_d_validateChecksum = 0,

    /// <summary>Checksums are not looked at.</summary>
    ZSTD_d_ignoreChecksum = 1,
}

/// <summary>The values of <see cref="ZSTD_dParameter.ZSTD_d_refMultipleDDicts"/>.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_refMultipleDDicts_e
{
    /// <summary>A referenced dictionary replaces the one before.</summary>
    ZSTD_rmd_refSingleDDict = 0,

    /// <summary>Referenced dictionaries are collected, and a frame's ID chooses among them.</summary>
    ZSTD_rmd_refMultipleDDicts = 1,
}

/// <summary>The values of <see cref="ZSTD_cParameter.ZSTD_c_forceAttachDict"/>.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_dictAttachPref_e
{
    /// <summary>libzstd chooses.</summary>
    ZSTD_dictDefaultAttach = 0,

    /// <summary>The dictionary's tables are never copied.</summary>
    ZSTD_dictForceAttach = 1,

    /// <summary>The dictionary's tables are always copied.</summary>
    ZSTD_dictForceCopy = 2,

    /// <summary>The dictionary is always loaded again.</summary>
    ZSTD_dictForceLoad = 3,
}

/// <summary>The values of <see cref="ZSTD_cParameter.ZSTD_c_literalCompressionMode"/>.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_literalCompressionMode_e
{
    /// <summary>The level chooses.</summary>
    ZSTD_lcm_auto = 0,

    /// <summary>Literals are compressed when that gains.</summary>
    ZSTD_lcm_huffman = 1,

    /// <summary>Literals are not compressed.</summary>
    ZSTD_lcm_uncompressed = 2,
}

/// <summary>A feature that libzstd may choose itself.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_ParamSwitch_e
{
    /// <summary>libzstd chooses.</summary>
    ZSTD_ps_auto = 0,

    /// <summary>On.</summary>
    ZSTD_ps_enable = 1,

    /// <summary>Off.</summary>
    ZSTD_ps_disable = 2,
}

/// <summary>Whether sequences mark where blocks end.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_SequenceFormat_e
{
    /// <summary>Sequences alone.</summary>
    ZSTD_sf_noBlockDelimiters = 0,

    /// <summary>A delimiter ends each block.</summary>
    ZSTD_sf_explicitBlockDelimiters = 1,
}

/// <summary>What <see cref="LibZstd.ZSTD_decompressContinue"/> takes next.</summary>
[Experimental(LibZstd.ExperimentalApi)]
public enum ZSTD_nextInputType_e
{
    /// <summary>The frame header.</summary>
    ZSTDnit_frameHeader = 0,

    /// <summary>A block header.</summary>
    ZSTDnit_blockHeader = 1,

    /// <summary>A block.</summary>
    ZSTDnit_block = 2,

    /// <summary>The last block.</summary>
    ZSTDnit_lastBlock = 3,

    /// <summary>The checksum.</summary>
    ZSTDnit_checksum = 4,

    /// <summary>A skippable frame.</summary>
    ZSTDnit_skippableFrame = 5,
}

/// <summary>
/// The allocator of <see cref="LibZstd.ZSTD_createCCtx_advanced"/> and the like: both functions or neither. libzstd may
/// call them from its worker threads, and an exception must not leave them.
/// </summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ZSTD_customMem
{
    /// <summary><c>ZSTD_allocFunction</c>: (opaque, size) gives memory or null.</summary>
    public delegate* unmanaged[Cdecl]<void*, nuint, void*> customAlloc;

    /// <summary><c>ZSTD_freeFunction</c>: (opaque, address) frees it.</summary>
    public delegate* unmanaged[Cdecl]<void*, void*, void> customFree;

    /// <summary>Given to both functions.</summary>
    public void* opaque;
}

/// <summary>How far a frame has come, as <see cref="LibZstd.ZSTD_getFrameProgression"/> says.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_frameProgression
{
    /// <summary>Input read and buffered.</summary>
    public ulong ingested;

    /// <summary>Input compressed.</summary>
    public ulong consumed;

    /// <summary>Output made.</summary>
    public ulong produced;

    /// <summary>Output flushed.</summary>
    public ulong flushed;

    /// <summary>The latest job started, with worker threads.</summary>
    public uint currentJobID;

    /// <summary>Workers compressing now.</summary>
    public uint nbActiveWorkers;
}

/// <summary>The parameters of the COVER dictionary builder; 0 means the default except for k and d.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZDICT_cover_params_t
{
    /// <summary>The segment size.</summary>
    public uint k;

    /// <summary>The dmer size.</summary>
    public uint d;

    /// <summary>The steps of an optimization.</summary>
    public uint steps;

    /// <summary>The threads of an optimization.</summary>
    public uint nbThreads;

    /// <summary>The part of the samples trained on, the rest testing.</summary>
    public double splitPoint;

    /// <summary>1 looks for a smaller dictionary that does nearly as well.</summary>
    public uint shrinkDict;

    /// <summary>How much worse, in percent, a smaller dictionary may be.</summary>
    public uint shrinkDictMaxRegression;

    /// <summary>The level, the messages and the ID.</summary>
    public ZDICT_params_t zParams;
}

/// <summary>The parameters of the fast COVER dictionary builder; 0 means the default except for k and d.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZDICT_fastCover_params_t
{
    /// <summary>The segment size.</summary>
    public uint k;

    /// <summary>The dmer size.</summary>
    public uint d;

    /// <summary>The binary logarithm of the size of the frequency array.</summary>
    public uint f;

    /// <summary>The steps of an optimization.</summary>
    public uint steps;

    /// <summary>The threads of an optimization.</summary>
    public uint nbThreads;

    /// <summary>The part of the samples trained on, the rest testing.</summary>
    public double splitPoint;

    /// <summary>The acceleration, from 1 to 10.</summary>
    public uint accel;

    /// <summary>1 looks for a smaller dictionary that does nearly as well.</summary>
    public uint shrinkDict;

    /// <summary>How much worse, in percent, a smaller dictionary may be.</summary>
    public uint shrinkDictMaxRegression;

    /// <summary>The level, the messages and the ID.</summary>
    public ZDICT_params_t zParams;
}

/// <summary>The parameters of the older dictionary builder.</summary>
[Experimental(LibZstd.ExperimentalApi)]
[StructLayout(LayoutKind.Sequential)]
public struct ZDICT_legacy_params_t
{
    /// <summary>0 for the default; larger selects more.</summary>
    public uint selectivityLevel;

    /// <summary>The level, the messages and the ID.</summary>
    public ZDICT_params_t zParams;
}

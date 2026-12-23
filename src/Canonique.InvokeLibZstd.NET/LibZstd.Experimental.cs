// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

// These declarations are the experimental API itself.
#pragma warning disable CLZ0001

namespace Canonique.InvokeLibZstd;

// What zstd.h and zdict.h declare only under ZSTD_STATIC_LINKING_ONLY and ZDICT_STATIC_LINKING_ONLY, in their order.
public static unsafe partial class LibZstd
{
    /// <summary>The diagnostic ID of every experimental member and type.</summary>
    internal const string ExperimentalApi = "CLZ0001";

    // Constants

    /// <summary>The size of the longest frame header.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_FRAMEHEADERSIZE_MAX = 18;

    /// <summary>The size of the header of a skippable frame.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_SKIPPABLEHEADERSIZE = 8;

    /// <summary>The largest window log of a 32-bit process.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_WINDOWLOG_MAX_32 = 30;

    /// <summary>The largest window log of a 64-bit process.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_WINDOWLOG_MAX_64 = 31;

    /// <summary>The smallest window log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_WINDOWLOG_MIN = 10;

    /// <summary>The smallest hash log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_HASHLOG_MIN = 6;

    /// <summary>The largest chain log of a 32-bit process.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_CHAINLOG_MAX_32 = 29;

    /// <summary>The largest chain log of a 64-bit process.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_CHAINLOG_MAX_64 = 30;

    /// <summary>The smallest chain log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_CHAINLOG_MIN = ZSTD_HASHLOG_MIN;

    /// <summary>The smallest search log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_SEARCHLOG_MIN = 1;

    /// <summary>The largest minimal match, of <see cref="ZSTD_strategy.ZSTD_fast"/> alone.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_MINMATCH_MAX = 7;

    /// <summary>The smallest minimal match, of <see cref="ZSTD_strategy.ZSTD_btopt"/> and above alone.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_MINMATCH_MIN = 3;

    /// <summary>The largest target length.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_TARGETLENGTH_MAX = ZSTD_BLOCKSIZE_MAX;

    /// <summary>The smallest target length.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_TARGETLENGTH_MIN = 0;

    /// <summary>The fastest strategy.</summary>
    [Experimental(ExperimentalApi)]
    public const ZSTD_strategy ZSTD_STRATEGY_MIN = ZSTD_strategy.ZSTD_fast;

    /// <summary>The strongest strategy.</summary>
    [Experimental(ExperimentalApi)]
    public const ZSTD_strategy ZSTD_STRATEGY_MAX = ZSTD_strategy.ZSTD_btultra2;

    /// <summary>The smallest value <see cref="ZSTD_cParameter.ZSTD_c_maxBlockSize"/> takes.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_BLOCKSIZE_MAX_MIN = 1 << 10;

    /// <summary>The smallest overlap log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_OVERLAPLOG_MIN = 0;

    /// <summary>The largest overlap log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_OVERLAPLOG_MAX = 9;

    /// <summary>The largest window log a streaming decompression accepts unless told otherwise.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_WINDOWLOG_LIMIT_DEFAULT = 27;

    /// <summary>The smallest long-distance hash log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_LDM_HASHLOG_MIN = ZSTD_HASHLOG_MIN;

    /// <summary>The smallest value of the smallest long-distance match.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_LDM_MINMATCH_MIN = 4;

    /// <summary>The largest value of the smallest long-distance match.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_LDM_MINMATCH_MAX = 4096;

    /// <summary>The smallest long-distance bucket size log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_LDM_BUCKETSIZELOG_MIN = 1;

    /// <summary>The largest long-distance bucket size log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_LDM_BUCKETSIZELOG_MAX = 8;

    /// <summary>The smallest long-distance hash rate log.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_LDM_HASHRATELOG_MIN = 0;

    /// <summary>The smallest target compressed block size.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_TARGETCBLOCKSIZE_MIN = 1340;

    /// <summary>The largest target compressed block size.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_TARGETCBLOCKSIZE_MAX = ZSTD_BLOCKSIZE_MAX;

    /// <summary>The smallest source size hint.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_SRCSIZEHINT_MIN = 0;

    /// <summary>The largest source size hint, C's <c>INT_MAX</c>.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_SRCSIZEHINT_MAX = int.MaxValue;

    /// <summary>The largest block splitter level.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZSTD_BLOCKSPLITTER_LEVEL_MAX = 6;

    /// <summary>The smallest dictionary the builders make.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZDICT_DICTSIZE_MIN = 256;

    /// <summary>The header calls it deprecated.</summary>
    [Experimental(ExperimentalApi)]
    public const int ZDICT_CONTENTSIZE_MIN = 128;

    /// <summary>The largest window log of this process.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_WINDOWLOG_MAX => IntPtr.Size == 4 ? ZSTD_WINDOWLOG_MAX_32 : ZSTD_WINDOWLOG_MAX_64;

    /// <summary>The largest hash log of this process.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_HASHLOG_MAX => ZSTD_WINDOWLOG_MAX < 30 ? ZSTD_WINDOWLOG_MAX : 30;

    /// <summary>The largest chain log of this process.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_CHAINLOG_MAX => IntPtr.Size == 4 ? ZSTD_CHAINLOG_MAX_32 : ZSTD_CHAINLOG_MAX_64;

    /// <summary>The largest search log of this process.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_SEARCHLOG_MAX => ZSTD_WINDOWLOG_MAX - 1;

    /// <summary>The largest long-distance hash log of this process.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_LDM_HASHLOG_MAX => ZSTD_HASHLOG_MAX;

    /// <summary>The largest long-distance hash rate log of this process.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_LDM_HASHRATELOG_MAX => ZSTD_WINDOWLOG_MAX - ZSTD_HASHLOG_MIN;

    /// <summary>What a sequence producer returns when it fails, C's <c>(size_t)-1</c>.</summary>
    [Experimental(ExperimentalApi)]
    public static nuint ZSTD_SEQUENCE_PRODUCER_ERROR => nuint.MaxValue;

    /// <summary>The custom allocator that is none: libzstd then uses <c>malloc</c> and <c>free</c>.</summary>
    [Experimental(ExperimentalApi)]
    public static ZSTD_customMem ZSTD_defaultCMem => default;

    // Function-like macros

    /// <summary>The bytes <see cref="ZSTD_frameHeaderSize"/> needs of a frame of a format.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_FRAMEHEADERSIZE_PREFIX(ZSTD_format_e format) => format == ZSTD_format_e.ZSTD_f_zstd1 ? 5 : 1;

    /// <summary>The size of the shortest frame header of a format.</summary>
    [Experimental(ExperimentalApi)]
    public static int ZSTD_FRAMEHEADERSIZE_MIN(ZSTD_format_e format) => format == ZSTD_format_e.ZSTD_f_zstd1 ? 6 : 2;

    /// <summary>
    /// The margin in-place decompression of one frame needs, from the size of its content and its block size, the smaller
    /// of the window size and <see cref="ZSTD_BLOCKSIZE_MAX"/>. <see cref="ZSTD_decompressionMargin"/> reads it from the
    /// frames themselves, and takes several.
    /// </summary>
    [Experimental(ExperimentalApi)]
    public static nuint ZSTD_DECOMPRESSION_MARGIN(nuint originalSize, nuint blockSize)
        => ZSTD_FRAMEHEADERSIZE_MAX + 4 + (originalSize == 0 ? 0 : 3 * ((originalSize + blockSize - 1) / blockSize)) + blockSize;

    // Frame header and size functions

    /// <summary>The content size of all frames of <paramref name="src"/>; <see cref="ZSTD_CONTENTSIZE_UNKNOWN"/> or <see cref="ZSTD_CONTENTSIZE_ERROR"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ulong ZSTD_findDecompressedSize(void* src, nuint srcSize);

    /// <summary>An upper bound of the content of all frames of <paramref name="src"/>, or <see cref="ZSTD_CONTENTSIZE_ERROR"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ulong ZSTD_decompressBound(void* src, nuint srcSize);

    /// <summary>The size of the header of the frame <paramref name="src"/> starts with, or an error code.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_frameHeaderSize(void* src, nuint srcSize);

    /// <summary><see cref="ZSTD_getFrameHeader"/> for a frame of a given format.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_getFrameHeader_advanced(ZSTD_FrameHeader* zfhPtr, void* src, nuint srcSize, ZSTD_format_e format);

    /// <summary>How much longer than the content the buffer of an in-place decompression of these frames has to be.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressionMargin(void* src, nuint srcSize);

    // Sequences

    /// <summary>The most sequences <paramref name="srcSize"/> bytes make.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sequenceBound(nuint srcSize);

    /// <summary>The sequences libzstd finds in <paramref name="src"/>, for debugging; how many, or an error code.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("For debugging only, will be replaced by ZSTD_extractSequences()")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_generateSequences(ZSTD_CCtx* zc, ZSTD_Sequence* outSeqs, nuint outSeqsCapacity, void* src, nuint srcSize);

    /// <summary>Merges the block delimiters into the literals, in place; how many sequences are left.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_mergeBlockDelimiters(ZSTD_Sequence* sequences, nuint seqsSize);

    /// <summary>Compresses <paramref name="src"/> into one frame from the sequences of a matcher of the caller's.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressSequences(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, ZSTD_Sequence* inSeqs, nuint inSeqsSize, void* src, nuint srcSize);

    /// <summary>
    /// <see cref="ZSTD_compressSequences"/> from the literals alone. <paramref name="literals"/> has to have
    /// <paramref name="litBufCapacity"/> bytes, at least 8 more than <paramref name="litSize"/>.
    /// </summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressSequencesAndLiterals(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, ZSTD_Sequence* inSeqs, nuint nbSequences, void* literals, nuint litSize, nuint litBufCapacity, nuint decompressedSize);

    // Skippable frames

    /// <summary>Writes <paramref name="src"/> as a skippable frame with the magic number of a variant from 0 to 15.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_writeSkippableFrame(void* dst, nuint dstCapacity, void* src, nuint srcSize, uint magicVariant);

    /// <summary>Copies the content of the skippable frame <paramref name="src"/> starts with; <paramref name="magicVariant"/> may be null.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_readSkippableFrame(void* dst, nuint dstCapacity, uint* magicVariant, void* src, nuint srcSize);

    /// <summary>1 when <paramref name="buffer"/> starts like a skippable frame.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_isSkippableFrame(void* buffer, nuint size);

    // Memory estimates

    /// <summary>The memory one-shot compression needs at any level up to <paramref name="maxCompressionLevel"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCCtxSize(int maxCompressionLevel);

    /// <summary>The memory one-shot compression needs with these parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCCtxSize_usingCParams(ZSTD_compressionParameters cParams);

    /// <summary>The memory one-shot compression needs with these parameters; an error code with worker threads.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCCtxSize_usingCCtxParams(ZSTD_CCtx_params* @params);

    /// <summary>The memory of a decompression context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateDCtxSize();

    /// <summary>The memory streaming compression needs at any level up to <paramref name="maxCompressionLevel"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCStreamSize(int maxCompressionLevel);

    /// <summary>The memory streaming compression needs with these parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCStreamSize_usingCParams(ZSTD_compressionParameters cParams);

    /// <summary>The memory streaming compression needs with these parameters; an error code with worker threads.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCStreamSize_usingCCtxParams(ZSTD_CCtx_params* @params);

    /// <summary>The memory streaming decompression needs for windows up to <paramref name="maxWindowSize"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateDStreamSize(nuint maxWindowSize);

    /// <summary>The memory streaming decompression of the frame <paramref name="src"/> starts with needs.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateDStreamSize_fromFrame(void* src, nuint srcSize);

    /// <summary>The memory of a digested compression dictionary of a copied dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCDictSize(nuint dictSize, int compressionLevel);

    /// <summary>The memory of a digested compression dictionary with these parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateCDictSize_advanced(nuint dictSize, ZSTD_compressionParameters cParams, ZSTD_dictLoadMethod_e dictLoadMethod);

    /// <summary>The memory of a digested decompression dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_estimateDDictSize(nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod);

    // Objects in memory of the caller's

    /// <summary>A compression context in <paramref name="workspace"/>, 8-byte aligned; null when it does not fit. It is not freed.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CCtx* ZSTD_initStaticCCtx(void* workspace, nuint workspaceSize);

    /// <summary><see cref="ZSTD_initStaticCCtx"/> under the stream's name.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CStream* ZSTD_initStaticCStream(void* workspace, nuint workspaceSize);

    /// <summary>A decompression context in <paramref name="workspace"/>, 8-byte aligned; null when it does not fit. It is not freed.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DCtx* ZSTD_initStaticDCtx(void* workspace, nuint workspaceSize);

    /// <summary><see cref="ZSTD_initStaticDCtx"/> under the stream's name.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DStream* ZSTD_initStaticDStream(void* workspace, nuint workspaceSize);

    /// <summary>A digested compression dictionary in <paramref name="workspace"/>; null when it does not fit. It is not freed.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CDict* ZSTD_initStaticCDict(void* workspace, nuint workspaceSize, void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType, ZSTD_compressionParameters cParams);

    /// <summary>A digested decompression dictionary in <paramref name="workspace"/>; null when it does not fit. It is not freed.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DDict* ZSTD_initStaticDDict(void* workspace, nuint workspaceSize, void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType);

    // Custom memory allocation

    /// <summary>A compression context that allocates with <paramref name="customMem"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CCtx* ZSTD_createCCtx_advanced(ZSTD_customMem customMem);

    /// <summary>A compression stream that allocates with <paramref name="customMem"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CStream* ZSTD_createCStream_advanced(ZSTD_customMem customMem);

    /// <summary>A decompression context that allocates with <paramref name="customMem"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DCtx* ZSTD_createDCtx_advanced(ZSTD_customMem customMem);

    /// <summary>A decompression stream that allocates with <paramref name="customMem"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DStream* ZSTD_createDStream_advanced(ZSTD_customMem customMem);

    /// <summary>A digested compression dictionary with these parameters and this allocator.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CDict* ZSTD_createCDict_advanced(void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType, ZSTD_compressionParameters cParams, ZSTD_customMem customMem);

    // Thread pools

    /// <summary>A pool of threads for several compression contexts; free it with <see cref="ZSTD_freeThreadPool"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_threadPool* ZSTD_createThreadPool(nuint numThreads);

    /// <summary>Frees a thread pool, after every context that uses it; null is accepted.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern void ZSTD_freeThreadPool(ZSTD_threadPool* pool);

    /// <summary>Lets a context's workers run on <paramref name="pool"/>; null for a pool of its own.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_refThreadPool(ZSTD_CCtx* cctx, ZSTD_threadPool* pool);

    /// <summary>A digested compression dictionary with the parameters of <paramref name="cctxParams"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CDict* ZSTD_createCDict_advanced2(void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType, ZSTD_CCtx_params* cctxParams, ZSTD_customMem customMem);

    /// <summary>A digested decompression dictionary with this allocator.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DDict* ZSTD_createDDict_advanced(void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType, ZSTD_customMem customMem);

    // Advanced compression

    /// <summary>A digested compression dictionary that refers to <paramref name="dictBuffer"/>, which must outlive it.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CDict* ZSTD_createCDict_byReference(void* dictBuffer, nuint dictSize, int compressionLevel);

    /// <summary>The parameters of a level for an input and a dictionary of these sizes; 0 for unknown or none.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_compressionParameters ZSTD_getCParams(int compressionLevel, ulong estimatedSrcSize, nuint dictSize);

    /// <summary><see cref="ZSTD_getCParams"/> with the frame parameters at their defaults.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_parameters ZSTD_getParams(int compressionLevel, ulong estimatedSrcSize, nuint dictSize);

    /// <summary>0 when every parameter is within its bounds, an error code otherwise.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_checkCParams(ZSTD_compressionParameters @params);

    /// <summary>The parameters clamped to their bounds and fitted to an input and a dictionary of these sizes.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_compressionParameters ZSTD_adjustCParams(ZSTD_compressionParameters cPar, ulong srcSize, nuint dictSize);

    /// <summary>Sets all compression parameters of a context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_setCParams(ZSTD_CCtx* cctx, ZSTD_compressionParameters cparams);

    /// <summary>Sets all frame parameters of a context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_setFParams(ZSTD_CCtx* cctx, ZSTD_frameParameters fparams);

    /// <summary>Sets all compression and frame parameters of a context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_setParams(ZSTD_CCtx* cctx, ZSTD_parameters @params);

    /// <summary>Compresses with a dictionary and parameters of this call alone.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_compress2")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compress_advanced(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, void* dict, nuint dictSize, ZSTD_parameters @params);

    /// <summary><see cref="ZSTD_compress_usingCDict"/> with frame parameters.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_compress2 with ZSTD_CCtx_loadDictionary")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compress_usingCDict_advanced(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, ZSTD_CDict* cdict, ZSTD_frameParameters fParams);

    /// <summary><see cref="ZSTD_CCtx_loadDictionary"/> without the copy: <paramref name="dict"/> must outlive its use.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_loadDictionary_byReference(ZSTD_CCtx* cctx, void* dict, nuint dictSize);

    /// <summary><see cref="ZSTD_CCtx_refPrefix"/> with the prefix read as a given content type.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_refPrefix_advanced(ZSTD_CCtx* cctx, void* prefix, nuint prefixSize, ZSTD_dictContentType_e dictContentType);

    // Parameters

    /// <summary>The value of a compression parameter of a context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_getParameter(ZSTD_CCtx* cctx, ZSTD_cParameter param, int* value);

    /// <summary>A new set of compression parameters; free it with <see cref="ZSTD_freeCCtxParams"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CCtx_params* ZSTD_createCCtxParams();

    /// <summary>Frees a set of compression parameters; null is accepted.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeCCtxParams(ZSTD_CCtx_params* @params);

    /// <summary>Puts every parameter back to its default.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtxParams_reset(ZSTD_CCtx_params* @params);

    /// <summary>The parameters of a level, everything else at its default.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtxParams_init(ZSTD_CCtx_params* cctxParams, int compressionLevel);

    /// <summary>These compression and frame parameters, everything else at its default.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtxParams_init_advanced(ZSTD_CCtx_params* cctxParams, ZSTD_parameters @params);

    /// <summary><see cref="ZSTD_CCtx_setParameter"/> on a set of parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtxParams_setParameter(ZSTD_CCtx_params* @params, ZSTD_cParameter param, int value);

    /// <summary><see cref="ZSTD_CCtx_getParameter"/> on a set of parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtxParams_getParameter(ZSTD_CCtx_params* @params, ZSTD_cParameter param, int* value);

    /// <summary>Applies a set of parameters to a context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_setParametersUsingCCtxParams(ZSTD_CCtx* cctx, ZSTD_CCtx_params* @params);

    /// <summary><see cref="ZSTD_compressStream2"/> with its buffers as plain arguments.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressStream2_simpleArgs(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, nuint* dstPos, void* src, nuint srcSize, nuint* srcPos, ZSTD_EndDirective endOp);

    // Advanced decompression

    /// <summary>1 when <paramref name="buffer"/> starts with the magic number of a frame, skippable ones included.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_isFrame(void* buffer, nuint size);

    /// <summary><see cref="ZSTD_DCtx_loadDictionary"/> without the copy: <paramref name="dict"/> must outlive its use.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_loadDictionary_byReference(ZSTD_DCtx* dctx, void* dict, nuint dictSize);

    /// <summary><see cref="ZSTD_DCtx_refPrefix"/> with the prefix read as a given content type.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_refPrefix_advanced(ZSTD_DCtx* dctx, void* prefix, nuint prefixSize, ZSTD_dictContentType_e dictContentType);

    /// <summary>The largest window a streaming decompression accepts, in bytes.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_setMaxWindowSize(ZSTD_DCtx* dctx, nuint maxWindowSize);

    /// <summary>The value of a decompression parameter of a context.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_getParameter(ZSTD_DCtx* dctx, ZSTD_dParameter param, int* value);

    /// <summary>The format of the next frames.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_DCtx_setParameter() instead")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_setFormat(ZSTD_DCtx* dctx, ZSTD_format_e format);

    /// <summary><see cref="ZSTD_decompressStream"/> with its buffers as plain arguments.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressStream_simpleArgs(ZSTD_DCtx* dctx, void* dst, nuint dstCapacity, nuint* dstPos, void* src, nuint srcSize, nuint* srcPos);

    // Advanced streaming compression

    /// <summary>Starts a frame at a level with a known content size.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_CCtx_reset, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initCStream_srcSize(ZSTD_CStream* zcs, int compressionLevel, ulong pledgedSrcSize);

    /// <summary>Starts a frame at a level with a dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_CCtx_reset, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initCStream_usingDict(ZSTD_CStream* zcs, void* dict, nuint dictSize, int compressionLevel);

    /// <summary>Starts a frame with a dictionary, parameters and a content size.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_CCtx_reset, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initCStream_advanced(ZSTD_CStream* zcs, void* dict, nuint dictSize, ZSTD_parameters @params, ulong pledgedSrcSize);

    /// <summary>Starts a frame with a digested dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_CCtx_reset and ZSTD_CCtx_refCDict, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initCStream_usingCDict(ZSTD_CStream* zcs, ZSTD_CDict* cdict);

    /// <summary>Starts a frame with a digested dictionary, frame parameters and a content size.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_CCtx_reset and ZSTD_CCtx_refCDict, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initCStream_usingCDict_advanced(ZSTD_CStream* zcs, ZSTD_CDict* cdict, ZSTD_frameParameters fParams, ulong pledgedSrcSize);

    /// <summary>Starts a frame with the parameters of the previous one.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_CCtx_reset, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_resetCStream(ZSTD_CStream* zcs, ulong pledgedSrcSize);

    /// <summary>How far the current frame has come.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_frameProgression ZSTD_getFrameProgression(ZSTD_CCtx* cctx);

    /// <summary>The bytes that can be flushed at once.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_toFlushNow(ZSTD_CCtx* cctx);

    // Advanced streaming decompression

    /// <summary>Starts a frame with a dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_DCtx_reset + ZSTD_DCtx_loadDictionary, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initDStream_usingDict(ZSTD_DStream* zds, void* dict, nuint dictSize);

    /// <summary>Starts a frame with a digested dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_DCtx_reset + ZSTD_DCtx_refDDict, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initDStream_usingDDict(ZSTD_DStream* zds, ZSTD_DDict* ddict);

    /// <summary>Starts a new frame with the settings of the previous one.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZSTD_DCtx_reset, see zstd.h for detailed instructions")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_resetDStream(ZSTD_DStream* zds);

    // Block-level sequence producers

    /// <summary>
    /// Lets <paramref name="sequenceProducer"/> find the matches of each block, until the parameters are reset; null
    /// removes it. It is called while the context compresses, and an exception must not leave it.
    /// </summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern void ZSTD_registerSequenceProducer(ZSTD_CCtx* cctx, void* sequenceProducerState, delegate* unmanaged[Cdecl]<void*, ZSTD_Sequence*, nuint, void*, nuint, void*, nuint, int, nuint, nuint> sequenceProducer);

    /// <summary><see cref="ZSTD_registerSequenceProducer"/> on a set of parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern void ZSTD_CCtxParams_registerSequenceProducer(ZSTD_CCtx_params* @params, void* sequenceProducerState, delegate* unmanaged[Cdecl]<void*, ZSTD_Sequence*, nuint, void*, nuint, void*, nuint, int, nuint, nuint> sequenceProducer);

    // Buffer-less streaming (deprecated in libzstd)

    /// <summary>Starts a buffer-less frame at a level.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The buffer-less API is deprecated in favor of the normal streaming API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBegin(ZSTD_CCtx* cctx, int compressionLevel);

    /// <summary>Starts a buffer-less frame with a dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The buffer-less API is deprecated in favor of the normal streaming API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBegin_usingDict(ZSTD_CCtx* cctx, void* dict, nuint dictSize, int compressionLevel);

    /// <summary>Starts a buffer-less frame with a digested dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The buffer-less API is deprecated in favor of the normal streaming API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBegin_usingCDict(ZSTD_CCtx* cctx, ZSTD_CDict* cdict);

    /// <summary>Compresses the next part of a buffer-less frame.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The buffer-less API is deprecated in favor of the normal streaming API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressContinue(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    /// <summary>Compresses the last part of a buffer-less frame and ends it.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The buffer-less API is deprecated in favor of the normal streaming API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressEnd(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    /// <summary>Starts a buffer-less frame with a dictionary, parameters and a content size.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use advanced API to access custom parameters")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBegin_advanced(ZSTD_CCtx* cctx, void* dict, nuint dictSize, ZSTD_parameters @params, ulong pledgedSrcSize);

    /// <summary>Starts a buffer-less frame with a digested dictionary, frame parameters and a content size.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use advanced API to access custom parameters")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBegin_usingCDict_advanced(ZSTD_CCtx* cctx, ZSTD_CDict* cdict, ZSTD_frameParameters fParams, ulong pledgedSrcSize);

    /// <summary>The round buffer buffer-less decompression needs.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decodingBufferSize_min(ulong windowSize, ulong frameContentSize);

    /// <summary>Starts the buffer-less decompression of one frame.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressBegin(ZSTD_DCtx* dctx);

    /// <summary><see cref="ZSTD_decompressBegin"/> with a dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressBegin_usingDict(ZSTD_DCtx* dctx, void* dict, nuint dictSize);

    /// <summary><see cref="ZSTD_decompressBegin"/> with a digested dictionary.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressBegin_usingDDict(ZSTD_DCtx* dctx, ZSTD_DDict* ddict);

    /// <summary>How many bytes <see cref="ZSTD_decompressContinue"/> takes next; 0 at the end of the frame.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_nextSrcSizeToDecompress(ZSTD_DCtx* dctx);

    /// <summary>Decompresses the next part of a frame, of exactly the size asked for.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressContinue(ZSTD_DCtx* dctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    /// <summary>What the next part of the frame is.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_nextInputType_e ZSTD_nextInputType(ZSTD_DCtx* dctx);

    /// <summary>1 when this libzstd is built so that its output is the same as that of other such builds.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern int ZSTD_isDeterministicBuild();

    // Blocks (deprecated in libzstd)

    /// <summary>The largest block of the context's parameters.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The block API is deprecated in favor of the normal compression API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_getBlockSize(ZSTD_CCtx* cctx);

    /// <summary>Compresses one raw block; 0 when it does not compress.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The block API is deprecated in favor of the normal compression API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBlock(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    /// <summary>Decompresses one raw block.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The block API is deprecated in favor of the normal compression API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressBlock(ZSTD_DCtx* dctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    /// <summary>Tells the decompression of blocks about one that is stored as it is.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("The block API is deprecated in favor of the normal compression API. See docs.")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_insertBlock(ZSTD_DCtx* dctx, void* blockStart, nuint blockSize);

    // zdict.h

    /// <summary>Trains a dictionary with the COVER algorithm and these parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_trainFromBuffer_cover(void* dictBuffer, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples, ZDICT_cover_params_t parameters);

    /// <summary>COVER with the best parameters it finds, which it writes to <paramref name="parameters"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_optimizeTrainFromBuffer_cover(void* dictBuffer, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples, ZDICT_cover_params_t* parameters);

    /// <summary>Trains a dictionary with the fast COVER algorithm and these parameters.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_trainFromBuffer_fastCover(void* dictBuffer, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples, ZDICT_fastCover_params_t parameters);

    /// <summary>Fast COVER with the best parameters it finds, which it writes to <paramref name="parameters"/>.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_optimizeTrainFromBuffer_fastCover(void* dictBuffer, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples, ZDICT_fastCover_params_t* parameters);

    /// <summary>Trains a dictionary with the older algorithm.</summary>
    [Experimental(ExperimentalApi)]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_trainFromBuffer_legacy(void* dictBuffer, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples, ZDICT_legacy_params_t parameters);

    /// <summary>Puts a header with entropy tables before the content at the start of <paramref name="dictBuffer"/>.</summary>
    [Experimental(ExperimentalApi)]
    [Obsolete("use ZDICT_finalizeDictionary() instead")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_addEntropyTablesFromBuffer(void* dictBuffer, nuint dictContentSize, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples);
}

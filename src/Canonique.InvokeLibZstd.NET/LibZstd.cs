// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace Canonique.InvokeLibZstd;

/// <summary>
/// libzstd, one to one: every function of <c>zstd.h</c>, <c>zdict.h</c> and <c>zstd_errors.h</c>, with libzstd's own
/// names and C's types. Sizes are <see cref="nuint"/> (<c>size_t</c>), and a function that returns one returns an error
/// code when <see cref="ZSTD_isError"/> says so. The caller creates and frees every context. What the headers declare
/// only under <c>ZSTD_STATIC_LINKING_ONLY</c> or <c>ZDICT_STATIC_LINKING_ONLY</c> is marked experimental, with the
/// diagnostic <c>CLZ0001</c>: a new libzstd may change or remove it. <c>Canonique.LibZstd.NET</c> is the API to use;
/// this one is for what it does not cover.
/// </summary>
[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "C's names: ZSTD_compressBound and the macro ZSTD_COMPRESSBOUND.")]
public static unsafe partial class LibZstd
{
    /// <summary>The name P/Invoke loads: <c>libzstd.so</c>, <c>libzstd.dylib</c> or <c>libzstd.dll</c> from the package.</summary>
    public const string Library = "libzstd";

    /// <summary>The major version of the libzstd these declarations are written for.</summary>
    public const int ZSTD_VERSION_MAJOR = 1;

    /// <summary>The minor version of the libzstd these declarations are written for.</summary>
    public const int ZSTD_VERSION_MINOR = 6;

    /// <summary>The release number of the libzstd these declarations are written for.</summary>
    public const int ZSTD_VERSION_RELEASE = 0;

    /// <summary><c>major * 10000 + minor * 100 + release</c>, as <see cref="ZSTD_versionNumber"/> gives it.</summary>
    public const int ZSTD_VERSION_NUMBER = (ZSTD_VERSION_MAJOR * 100 * 100) + (ZSTD_VERSION_MINOR * 100) + ZSTD_VERSION_RELEASE;

    /// <summary>The version as text, as <see cref="ZSTD_versionString"/> gives it.</summary>
    public const string ZSTD_VERSION_STRING = "1.6.0";

    /// <summary>The compression level used when none is given.</summary>
    public const int ZSTD_CLEVEL_DEFAULT = 3;

    /// <summary>The first four bytes of a zstd frame, little-endian.</summary>
    public const uint ZSTD_MAGICNUMBER = 0xFD2FB528;

    /// <summary>The first four bytes of a zstd dictionary, little-endian.</summary>
    public const uint ZSTD_MAGIC_DICTIONARY = 0xEC30A437;

    /// <summary>The first of the sixteen magic numbers of skippable frames.</summary>
    public const uint ZSTD_MAGIC_SKIPPABLE_START = 0x184D2A50;

    /// <summary>The mask that tells a skippable frame's magic number.</summary>
    public const uint ZSTD_MAGIC_SKIPPABLE_MASK = 0xFFFFFFF0;

    /// <summary>The binary logarithm of the largest block.</summary>
    public const int ZSTD_BLOCKSIZELOG_MAX = 17;

    /// <summary>The largest block.</summary>
    public const int ZSTD_BLOCKSIZE_MAX = 1 << ZSTD_BLOCKSIZELOG_MAX;

    /// <summary><see cref="ZSTD_getFrameContentSize"/>: the frame does not say its content size.</summary>
    public const ulong ZSTD_CONTENTSIZE_UNKNOWN = unchecked(0UL - 1);

    /// <summary><see cref="ZSTD_getFrameContentSize"/>: the input is not a valid frame, or too short.</summary>
    public const ulong ZSTD_CONTENTSIZE_ERROR = unchecked(0UL - 2);

    /// <summary>The input <see cref="ZSTD_compressBound"/> and <see cref="ZSTD_COMPRESSBOUND"/> take stays below this.</summary>
    public static nuint ZSTD_MAX_INPUT_SIZE => unchecked((nuint)(IntPtr.Size == 8 ? 0xFF00FF00FF00FF00UL : 0xFF00FF00UL));

    /// <summary><see cref="ZSTD_compressBound"/> without the call; 0 for an input of <see cref="ZSTD_MAX_INPUT_SIZE"/> or more.</summary>
    public static nuint ZSTD_COMPRESSBOUND(nuint srcSize)
        => srcSize >= ZSTD_MAX_INPUT_SIZE ? 0 : srcSize + (srcSize >> 8) + (srcSize < (128 << 10) ? ((128 << 10) - srcSize) >> 11 : 0);

    // Version

    /// <summary>The version of the loaded libzstd, <c>major * 10000 + minor * 100 + release</c>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_versionNumber();

    /// <summary>The version of the loaded libzstd as text, such as <c>1.6.0</c>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern sbyte* ZSTD_versionString();

    // Simple API

    /// <summary>Compresses <paramref name="src"/> into <paramref name="dst"/> as one frame.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compress(void* dst, nuint dstCapacity, void* src, nuint srcSize, int compressionLevel);

    /// <summary>Decompresses one or more whole frames of <paramref name="src"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompress(void* dst, nuint dstCapacity, void* src, nuint compressedSize);

    /// <summary>The content size a frame header says; <see cref="ZSTD_CONTENTSIZE_UNKNOWN"/> or <see cref="ZSTD_CONTENTSIZE_ERROR"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ulong ZSTD_getFrameContentSize(void* src, nuint srcSize);

    /// <summary>Replaced by <see cref="ZSTD_getFrameContentSize"/>.</summary>
    [Obsolete("Replaced by ZSTD_getFrameContentSize")]
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ulong ZSTD_getDecompressedSize(void* src, nuint srcSize);

    /// <summary>The compressed size of the first frame of <paramref name="src"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_findFrameCompressedSize(void* src, nuint srcSize);

    /// <summary>Reads a frame header into <paramref name="zfhPtr"/>: 0 when done, more bytes needed, or an error code.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_getFrameHeader(ZSTD_FrameHeader* zfhPtr, void* src, nuint srcSize);

    // Helpers

    /// <summary>The largest compressed size of <paramref name="srcSize"/> bytes in one pass.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressBound(nuint srcSize);

    /// <summary>Whether a <c>size_t</c> result is an error code; 1 when it is.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_isError(nuint result);

    /// <summary>The error code of a result.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_ErrorCode ZSTD_getErrorCode(nuint functionResult);

    /// <summary>The name of the error of a result, as text libzstd owns.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern sbyte* ZSTD_getErrorName(nuint result);

    /// <summary>The lowest compression level, negative.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern int ZSTD_minCLevel();

    /// <summary>The highest compression level.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern int ZSTD_maxCLevel();

    /// <summary>The default compression level.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern int ZSTD_defaultCLevel();

    // Explicit contexts

    /// <summary>A new compression context; free it with <see cref="ZSTD_freeCCtx"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CCtx* ZSTD_createCCtx();

    /// <summary>Frees a compression context; null is accepted.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeCCtx(ZSTD_CCtx* cctx);

    /// <summary><see cref="ZSTD_compress"/> with a context of the caller's.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressCCtx(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, int compressionLevel);

    /// <summary>A new decompression context; free it with <see cref="ZSTD_freeDCtx"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DCtx* ZSTD_createDCtx();

    /// <summary>Frees a decompression context; null is accepted.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeDCtx(ZSTD_DCtx* dctx);

    /// <summary><see cref="ZSTD_decompress"/> with a context of the caller's.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressDCtx(ZSTD_DCtx* dctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    // Advanced compression

    /// <summary>The values a compression parameter takes.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_bounds ZSTD_cParam_getBounds(ZSTD_cParameter cParam);

    /// <summary>Sets a compression parameter for the next frames.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_setParameter(ZSTD_CCtx* cctx, ZSTD_cParameter param, int value);

    /// <summary>Says how many bytes the next frame will hold.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_setPledgedSrcSize(ZSTD_CCtx* cctx, ulong pledgedSrcSize);

    /// <summary>Resets the session, the parameters, or both.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_reset(ZSTD_CCtx* cctx, ZSTD_ResetDirective reset);

    /// <summary>Compresses one whole frame with the context's parameters.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compress2(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize);

    // Advanced decompression

    /// <summary>The values a decompression parameter takes.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_bounds ZSTD_dParam_getBounds(ZSTD_dParameter dParam);

    /// <summary>Sets a decompression parameter for the next frames.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_setParameter(ZSTD_DCtx* dctx, ZSTD_dParameter param, int value);

    /// <summary>Resets the session, the parameters, or both.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_reset(ZSTD_DCtx* dctx, ZSTD_ResetDirective reset);

    // Streaming compression

    /// <summary>A new compression stream, the same object as a compression context.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CStream* ZSTD_createCStream();

    /// <summary>Frees a compression stream; null is accepted.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeCStream(ZSTD_CStream* zcs);

    /// <summary>Compresses what <paramref name="input"/> holds into <paramref name="output"/>; the hint of bytes left to flush, or an error code.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressStream2(ZSTD_CCtx* cctx, ZSTD_outBuffer* output, ZSTD_inBuffer* input, ZSTD_EndDirective endOp);

    /// <summary>The input buffer size that suits streaming compression.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CStreamInSize();

    /// <summary>The output buffer size that suits streaming compression.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CStreamOutSize();

    /// <summary>Starts a new frame at <paramref name="compressionLevel"/> (the older streaming API).</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initCStream(ZSTD_CStream* zcs, int compressionLevel);

    /// <summary><see cref="ZSTD_compressStream2"/> with <see cref="ZSTD_EndDirective.ZSTD_e_continue"/> (the older streaming API).</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compressStream(ZSTD_CStream* zcs, ZSTD_outBuffer* output, ZSTD_inBuffer* input);

    /// <summary>Flushes what is buffered (the older streaming API).</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_flushStream(ZSTD_CStream* zcs, ZSTD_outBuffer* output);

    /// <summary>Ends the frame (the older streaming API).</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_endStream(ZSTD_CStream* zcs, ZSTD_outBuffer* output);

    // Streaming decompression

    /// <summary>A new decompression stream, the same object as a decompression context.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DStream* ZSTD_createDStream();

    /// <summary>Frees a decompression stream; null is accepted.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeDStream(ZSTD_DStream* zds);

    /// <summary>Starts decompressing a new frame (the older streaming API).</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_initDStream(ZSTD_DStream* zds);

    /// <summary>Decompresses what <paramref name="input"/> holds into <paramref name="output"/>; 0 at the end of a frame.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompressStream(ZSTD_DStream* zds, ZSTD_outBuffer* output, ZSTD_inBuffer* input);

    /// <summary>The input buffer size that suits streaming decompression.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DStreamInSize();

    /// <summary>The output buffer size that suits streaming decompression.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DStreamOutSize();

    // Dictionaries

    /// <summary>Compresses with a dictionary loaded for this call alone.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compress_usingDict(ZSTD_CCtx* ctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, void* dict, nuint dictSize, int compressionLevel);

    /// <summary>Decompresses with a dictionary loaded for this call alone.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompress_usingDict(ZSTD_DCtx* dctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, void* dict, nuint dictSize);

    /// <summary>A digested compression dictionary, copied from <paramref name="dictBuffer"/>; free it with <see cref="ZSTD_freeCDict"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_CDict* ZSTD_createCDict(void* dictBuffer, nuint dictSize, int compressionLevel);

    /// <summary>Frees a compression dictionary; null is accepted.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeCDict(ZSTD_CDict* CDict);

    /// <summary>Compresses with a digested dictionary.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_compress_usingCDict(ZSTD_CCtx* cctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, ZSTD_CDict* cdict);

    /// <summary>A digested decompression dictionary, copied from <paramref name="dictBuffer"/>; free it with <see cref="ZSTD_freeDDict"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DDict* ZSTD_createDDict(void* dictBuffer, nuint dictSize);

    /// <summary>A decompression dictionary that refers to <paramref name="dictBuffer"/>, which must outlive it.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern ZSTD_DDict* ZSTD_createDDict_byReference(void* dictBuffer, nuint dictSize);

    /// <summary>Frees a decompression dictionary; null is accepted.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_freeDDict(ZSTD_DDict* ddict);

    /// <summary>Decompresses with a digested dictionary.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_decompress_usingDDict(ZSTD_DCtx* dctx, void* dst, nuint dstCapacity, void* src, nuint srcSize, ZSTD_DDict* ddict);

    /// <summary>The ID of a dictionary; 0 for a raw-content one.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_getDictID_fromDict(void* dict, nuint dictSize);

    /// <summary>The ID of a digested compression dictionary.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_getDictID_fromCDict(ZSTD_CDict* cdict);

    /// <summary>The ID of a digested decompression dictionary.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_getDictID_fromDDict(ZSTD_DDict* ddict);

    /// <summary>The ID of the dictionary a frame needs; 0 when it needs none or does not say.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZSTD_getDictID_fromFrame(void* src, nuint srcSize);

    /// <summary>Loads a dictionary, copied, for the next frames.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_loadDictionary(ZSTD_CCtx* cctx, void* dict, nuint dictSize);

    /// <summary>Loads a dictionary for the next frames, copied or referred to, of a given content type.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_loadDictionary_advanced(ZSTD_CCtx* cctx, void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType);

    /// <summary>Uses a digested dictionary for the next frames.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_refCDict(ZSTD_CCtx* cctx, ZSTD_CDict* cdict);

    /// <summary>Uses a prefix, referred to, for the next frame alone.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_CCtx_refPrefix(ZSTD_CCtx* cctx, void* prefix, nuint prefixSize);

    /// <summary>Loads a dictionary, copied, for the next frames.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_loadDictionary(ZSTD_DCtx* dctx, void* dict, nuint dictSize);

    /// <summary>Loads a dictionary for the next frames, copied or referred to, of a given content type.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_loadDictionary_advanced(ZSTD_DCtx* dctx, void* dict, nuint dictSize, ZSTD_dictLoadMethod_e dictLoadMethod, ZSTD_dictContentType_e dictContentType);

    /// <summary>Uses a digested dictionary for the next frames.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_refDDict(ZSTD_DCtx* dctx, ZSTD_DDict* ddict);

    /// <summary>Uses a prefix, referred to, for the next frame alone.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_DCtx_refPrefix(ZSTD_DCtx* dctx, void* prefix, nuint prefixSize);

    // Memory

    /// <summary>The memory a compression context holds.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sizeof_CCtx(ZSTD_CCtx* cctx);

    /// <summary>The memory a decompression context holds.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sizeof_DCtx(ZSTD_DCtx* dctx);

    /// <summary>The memory a compression stream holds.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sizeof_CStream(ZSTD_CStream* zcs);

    /// <summary>The memory a decompression stream holds.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sizeof_DStream(ZSTD_DStream* zds);

    /// <summary>The memory a digested compression dictionary holds.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sizeof_CDict(ZSTD_CDict* cdict);

    /// <summary>The memory a digested decompression dictionary holds.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZSTD_sizeof_DDict(ZSTD_DDict* ddict);

    // zstd_errors.h

    /// <summary>The text of an error code, as text libzstd owns.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern sbyte* ZSTD_getErrorString(ZSTD_ErrorCode code);

    // zdict.h

    /// <summary>Trains a dictionary from samples laid end to end in <paramref name="samplesBuffer"/>.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_trainFromBuffer(void* dictBuffer, nuint dictBufferCapacity, void* samplesBuffer, nuint* samplesSizes, uint nbSamples);

    /// <summary>Makes a dictionary of <paramref name="dictContent"/>, with entropy tables from the samples.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_finalizeDictionary(void* dstDictBuffer, nuint maxDictSize, void* dictContent, nuint dictContentSize, void* samplesBuffer, nuint* samplesSizes, uint nbSamples, ZDICT_params_t parameters);

    /// <summary>The ID of a dictionary; 0 when it is not one.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZDICT_getDictID(void* dictBuffer, nuint dictSize);

    /// <summary>The size of a dictionary's header, or an error code.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern nuint ZDICT_getDictHeaderSize(void* dictBuffer, nuint dictSize);

    /// <summary>Whether a ZDICT result is an error code; 1 when it is.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern uint ZDICT_isError(nuint errorCode);

    /// <summary>The name of the error of a ZDICT result.</summary>
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    public static extern sbyte* ZDICT_getErrorName(nuint errorCode);
}

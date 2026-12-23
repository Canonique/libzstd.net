// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Canonique.InvokeLibZstd;

/// <summary>A compression context, opaque; only ever used through a pointer.</summary>
public struct ZSTD_CCtx
{
}

/// <summary>A decompression context, opaque; only ever used through a pointer.</summary>
public struct ZSTD_DCtx
{
}

/// <summary>
/// A compression stream: in libzstd the same object as <see cref="ZSTD_CCtx"/>, so a pointer to one may be cast to the
/// other.
/// </summary>
public struct ZSTD_CStream
{
}

/// <summary>
/// A decompression stream: in libzstd the same object as <see cref="ZSTD_DCtx"/>, so a pointer to one may be cast to the
/// other.
/// </summary>
public struct ZSTD_DStream
{
}

/// <summary>A digested compression dictionary, opaque.</summary>
public struct ZSTD_CDict
{
}

/// <summary>A digested decompression dictionary, opaque.</summary>
public struct ZSTD_DDict
{
}

/// <summary>Whether a frame holds data or is skippable.</summary>
public enum ZSTD_FrameType_e
{
    /// <summary>A zstd frame.</summary>
    ZSTD_frame,

    /// <summary>A skippable frame.</summary>
    ZSTD_skippableFrame,
}

/// <summary>What a frame header says, as <see cref="LibZstd.ZSTD_getFrameHeader"/> reads it.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_FrameHeader
{
    /// <summary>The content size; <see cref="LibZstd.ZSTD_CONTENTSIZE_UNKNOWN"/> when the frame does not say.</summary>
    public ulong frameContentSize;

    /// <summary>The window size; 0 for a skippable frame.</summary>
    public ulong windowSize;

    /// <summary>The largest block.</summary>
    public uint blockSizeMax;

    /// <summary>A zstd frame or a skippable one.</summary>
    public ZSTD_FrameType_e frameType;

    /// <summary>The size of the header.</summary>
    public uint headerSize;

    /// <summary>The ID of the dictionary the frame needs; 0 for none.</summary>
    public uint dictID;

    /// <summary>Whether the frame ends with a checksum.</summary>
    public uint checksumFlag;

    /// <summary>Reserved.</summary>
    public uint _reserved1;

    /// <summary>Reserved.</summary>
    public uint _reserved2;
}

/// <summary>The search strategies, from the fastest to the strongest.</summary>
public enum ZSTD_strategy
{
    /// <summary>fast</summary>
    ZSTD_fast = 1,

    /// <summary>dfast</summary>
    ZSTD_dfast = 2,

    /// <summary>greedy</summary>
    ZSTD_greedy = 3,

    /// <summary>lazy</summary>
    ZSTD_lazy = 4,

    /// <summary>lazy2</summary>
    ZSTD_lazy2 = 5,

    /// <summary>btlazy2</summary>
    ZSTD_btlazy2 = 6,

    /// <summary>btopt</summary>
    ZSTD_btopt = 7,

    /// <summary>btultra</summary>
    ZSTD_btultra = 8,

    /// <summary>btultra2</summary>
    ZSTD_btultra2 = 9,
}

/// <summary>
/// The compression parameters of <see cref="LibZstd.ZSTD_CCtx_setParameter"/>. The experimental ones have their name
/// and libzstd's <c>ZSTD_c_experimentalParamN</c>.
/// </summary>
[SuppressMessage("Design", "CA1069:Enums values should not be duplicated", Justification = "zstd.h names each of these values twice.")]
public enum ZSTD_cParameter
{
    /// <summary>The compression level; 0 for the default.</summary>
    ZSTD_c_compressionLevel = 100,

    /// <summary>The binary logarithm of the largest back-reference distance.</summary>
    ZSTD_c_windowLog = 101,

    /// <summary>The binary logarithm of the size of the initial probe table.</summary>
    ZSTD_c_hashLog = 102,

    /// <summary>The binary logarithm of the size of the multi-probe search table.</summary>
    ZSTD_c_chainLog = 103,

    /// <summary>The binary logarithm of the number of searches.</summary>
    ZSTD_c_searchLog = 104,

    /// <summary>The smallest match length searched for.</summary>
    ZSTD_c_minMatch = 105,

    /// <summary>Depends on the strategy: the match length that stops the search, or the step of fast.</summary>
    ZSTD_c_targetLength = 106,

    /// <summary>The search strategy, a <see cref="ZSTD_strategy"/>.</summary>
    ZSTD_c_strategy = 107,

    /// <summary>The compressed block size aimed at; 0 for none.</summary>
    ZSTD_c_targetCBlockSize = 130,

    /// <summary>Long-distance matching.</summary>
    ZSTD_c_enableLongDistanceMatching = 160,

    /// <summary>The binary logarithm of the long-distance table.</summary>
    ZSTD_c_ldmHashLog = 161,

    /// <summary>The smallest long-distance match.</summary>
    ZSTD_c_ldmMinMatch = 162,

    /// <summary>The binary logarithm of the long-distance bucket size.</summary>
    ZSTD_c_ldmBucketSizeLog = 163,

    /// <summary>The binary logarithm of how often a long-distance entry is inserted.</summary>
    ZSTD_c_ldmHashRateLog = 164,

    /// <summary>Whether the frame header says the content size; 1 by default.</summary>
    ZSTD_c_contentSizeFlag = 200,

    /// <summary>Whether the frame ends with a checksum; 0 by default.</summary>
    ZSTD_c_checksumFlag = 201,

    /// <summary>Whether the frame header says the dictionary ID; 1 by default.</summary>
    ZSTD_c_dictIDFlag = 202,

    /// <summary>Worker threads; 0 compresses on the caller's thread.</summary>
    ZSTD_c_nbWorkers = 400,

    /// <summary>The size of each worker's job.</summary>
    ZSTD_c_jobSize = 401,

    /// <summary>How much of a job overlaps the previous one.</summary>
    ZSTD_c_overlapLog = 402,

    /// <summary>Blocks that rsync can match, at a small loss; needs worker threads.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_rsyncable = 500,

    /// <summary>The same as <see cref="ZSTD_c_rsyncable"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam1 = 500,

    /// <summary>The frame format, a <see cref="ZSTD_format_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_format = 10,

    /// <summary>The same as <see cref="ZSTD_c_format"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam2 = 10,

    /// <summary>Keeps back-references within the window, even into a dictionary.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_forceMaxWindow = 1000,

    /// <summary>The same as <see cref="ZSTD_c_forceMaxWindow"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam3 = 1000,

    /// <summary>Whether a digested dictionary is attached or copied, a <see cref="ZSTD_dictAttachPref_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_forceAttachDict = 1001,

    /// <summary>The same as <see cref="ZSTD_c_forceAttachDict"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam4 = 1001,

    /// <summary>Whether literals are compressed, a <see cref="ZSTD_literalCompressionMode_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_literalCompressionMode = 1002,

    /// <summary>The same as <see cref="ZSTD_c_literalCompressionMode"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam5 = 1002,

    /// <summary>About how large the input is, when its size is not known.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_srcSizeHint = 1004,

    /// <summary>The same as <see cref="ZSTD_c_srcSizeHint"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam7 = 1004,

    /// <summary>A digested dictionary made for faster searches.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_enableDedicatedDictSearch = 1005,

    /// <summary>The same as <see cref="ZSTD_c_enableDedicatedDictSearch"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam8 = 1005,

    /// <summary>The caller promises not to change or move the input buffer.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_stableInBuffer = 1006,

    /// <summary>The same as <see cref="ZSTD_c_stableInBuffer"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam9 = 1006,

    /// <summary>The caller promises not to change the output buffer.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_stableOutBuffer = 1007,

    /// <summary>The same as <see cref="ZSTD_c_stableOutBuffer"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam10 = 1007,

    /// <summary>Whether given sequences mark the block ends, a <see cref="ZSTD_SequenceFormat_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_blockDelimiters = 1008,

    /// <summary>The same as <see cref="ZSTD_c_blockDelimiters"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam11 = 1008,

    /// <summary>Checks the sequences given to <see cref="LibZstd.ZSTD_compressSequences"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_validateSequences = 1009,

    /// <summary>The same as <see cref="ZSTD_c_validateSequences"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam12 = 1009,

    /// <summary>Whether blocks are split after the matches are found, a <see cref="ZSTD_ParamSwitch_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_splitAfterSequences = 1010,

    /// <summary>The same as <see cref="ZSTD_c_splitAfterSequences"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam13 = 1010,

    /// <summary>Whether the row-based match finder is used, a <see cref="ZSTD_ParamSwitch_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_useRowMatchFinder = 1011,

    /// <summary>The same as <see cref="ZSTD_c_useRowMatchFinder"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam14 = 1011,

    /// <summary>The same output with a prefix wherever it lies in memory.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_deterministicRefPrefix = 1012,

    /// <summary>The same as <see cref="ZSTD_c_deterministicRefPrefix"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam15 = 1012,

    /// <summary>Whether a digested dictionary's tables are fetched early, a <see cref="ZSTD_ParamSwitch_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_prefetchCDictTables = 1013,

    /// <summary>The same as <see cref="ZSTD_c_prefetchCDictTables"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam16 = 1013,

    /// <summary>libzstd finds the matches of a block the sequence producer fails on.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_enableSeqProducerFallback = 1014,

    /// <summary>The same as <see cref="ZSTD_c_enableSeqProducerFallback"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam17 = 1014,

    /// <summary>The largest block; 0 for the default.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_maxBlockSize = 1015,

    /// <summary>The same as <see cref="ZSTD_c_maxBlockSize"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam18 = 1015,

    /// <summary>Whether repeated offsets are looked for in given sequences, a <see cref="ZSTD_ParamSwitch_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_repcodeResolution = 1016,

    /// <summary>The same as <see cref="ZSTD_c_repcodeResolution"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam19 = 1016,

    /// <summary>How hard blocks are split before the matches are found; 0 for automatic.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_blockSplitterLevel = 1017,

    /// <summary>The same as <see cref="ZSTD_c_blockSplitterLevel"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_experimentalParam20 = 1017,

    /// <summary>The older name of <see cref="ZSTD_c_repcodeResolution"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_c_searchForExternalRepcodes = 1016,
}

/// <summary>The bounds of a parameter, or an error code in <see cref="error"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ZSTD_bounds
{
    /// <summary>An error code when <see cref="LibZstd.ZSTD_isError"/> says so.</summary>
    public nuint error;

    /// <summary>The smallest value, included.</summary>
    public int lowerBound;

    /// <summary>The largest value, included.</summary>
    public int upperBound;
}

/// <summary>What a reset forgets.</summary>
public enum ZSTD_ResetDirective
{
    /// <summary>The session; the parameters stay.</summary>
    ZSTD_reset_session_only = 1,

    /// <summary>The parameters; only between frames.</summary>
    ZSTD_reset_parameters = 2,

    /// <summary>Both.</summary>
    ZSTD_reset_session_and_parameters = 3,
}

/// <summary>
/// The decompression parameters of <see cref="LibZstd.ZSTD_DCtx_setParameter"/>. The experimental ones have their name
/// and libzstd's <c>ZSTD_d_experimentalParamN</c>.
/// </summary>
[SuppressMessage("Design", "CA1069:Enums values should not be duplicated", Justification = "zstd.h names each of these values twice.")]
public enum ZSTD_dParameter
{
    /// <summary>The binary logarithm of the largest window accepted.</summary>
    ZSTD_d_windowLogMax = 100,

    /// <summary>The frame format, a <see cref="ZSTD_format_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_format = 1000,

    /// <summary>The same as <see cref="ZSTD_d_format"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_experimentalParam1 = 1000,

    /// <summary>The caller promises not to change or move the output buffer.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_stableOutBuffer = 1001,

    /// <summary>The same as <see cref="ZSTD_d_stableOutBuffer"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_experimentalParam2 = 1001,

    /// <summary>Whether checksums are ignored, a <see cref="ZSTD_forceIgnoreChecksum_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_forceIgnoreChecksum = 1002,

    /// <summary>The same as <see cref="ZSTD_d_forceIgnoreChecksum"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_experimentalParam3 = 1002,

    /// <summary>Whether several dictionaries can be referenced, a <see cref="ZSTD_refMultipleDDicts_e"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_refMultipleDDicts = 1003,

    /// <summary>The same as <see cref="ZSTD_d_refMultipleDDicts"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_experimentalParam4 = 1003,

    /// <summary>Turns the Huffman decoder's assembly off.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_disableHuffmanAssembly = 1004,

    /// <summary>The same as <see cref="ZSTD_d_disableHuffmanAssembly"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_experimentalParam5 = 1004,

    /// <summary>The largest block accepted; 0 for the default.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_maxBlockSize = 1005,

    /// <summary>The same as <see cref="ZSTD_d_maxBlockSize"/>.</summary>
    [Experimental(LibZstd.ExperimentalApi)]
    ZSTD_d_experimentalParam6 = 1005,
}

/// <summary>Input of streaming: <see cref="pos"/> moves as libzstd reads.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ZSTD_inBuffer
{
    /// <summary>The start of the input.</summary>
    public void* src;

    /// <summary>The size of the input.</summary>
    public nuint size;

    /// <summary>Where libzstd has read to.</summary>
    public nuint pos;
}

/// <summary>Output of streaming: <see cref="pos"/> moves as libzstd writes.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ZSTD_outBuffer
{
    /// <summary>The start of the output.</summary>
    public void* dst;

    /// <summary>The size of the output.</summary>
    public nuint size;

    /// <summary>Where libzstd has written to.</summary>
    public nuint pos;
}

/// <summary>What a call of <see cref="LibZstd.ZSTD_compressStream2"/> does with what it is given.</summary>
public enum ZSTD_EndDirective
{
    /// <summary>Takes input and writes what it can.</summary>
    ZSTD_e_continue = 0,

    /// <summary>Flushes what is buffered; the frame goes on.</summary>
    ZSTD_e_flush = 1,

    /// <summary>Ends the frame.</summary>
    ZSTD_e_end = 2,
}

/// <summary>How a dictionary is read.</summary>
public enum ZSTD_dictContentType_e
{
    /// <summary>A zstd dictionary if it starts like one, raw content otherwise.</summary>
    ZSTD_dct_auto = 0,

    /// <summary>Raw content, whatever it starts with.</summary>
    ZSTD_dct_rawContent = 1,

    /// <summary>A zstd dictionary; an error otherwise.</summary>
    ZSTD_dct_fullDict = 2,
}

/// <summary>Whether a dictionary is copied or referred to.</summary>
public enum ZSTD_dictLoadMethod_e
{
    /// <summary>Copied.</summary>
    ZSTD_dlm_byCopy = 0,

    /// <summary>Referred to; the buffer must outlive its use.</summary>
    ZSTD_dlm_byRef = 1,
}

/// <summary>The parameters of <see cref="LibZstd.ZDICT_finalizeDictionary"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ZDICT_params_t
{
    /// <summary>The level the dictionary is optimized for; 0 for the default.</summary>
    public int compressionLevel;

    /// <summary>0 prints nothing, 1 errors, 2 progress, 3 details, 4 debug.</summary>
    public uint notificationLevel;

    /// <summary>The ID to give the dictionary; 0 for a random one.</summary>
    public uint dictID;
}

/// <summary>The error codes of libzstd, as <see cref="LibZstd.ZSTD_getErrorCode"/> gives them.</summary>
public enum ZSTD_ErrorCode
{
#pragma warning disable CS1591 // The names say what each is.
    ZSTD_error_no_error = 0,
    ZSTD_error_GENERIC = 1,
    ZSTD_error_prefix_unknown = 10,
    ZSTD_error_version_unsupported = 12,
    ZSTD_error_frameParameter_unsupported = 14,
    ZSTD_error_frameParameter_windowTooLarge = 16,
    ZSTD_error_corruption_detected = 20,
    ZSTD_error_checksum_wrong = 22,
    ZSTD_error_literals_headerWrong = 24,
    ZSTD_error_dictionary_corrupted = 30,
    ZSTD_error_dictionary_wrong = 32,
    ZSTD_error_dictionaryCreation_failed = 34,
    ZSTD_error_parameter_unsupported = 40,
    ZSTD_error_parameter_combination_unsupported = 41,
    ZSTD_error_parameter_outOfBound = 42,
    ZSTD_error_tableLog_tooLarge = 44,
    ZSTD_error_maxSymbolValue_tooLarge = 46,
    ZSTD_error_maxSymbolValue_tooSmall = 48,
    ZSTD_error_cannotProduce_uncompressedBlock = 49,
    ZSTD_error_stabilityCondition_notRespected = 50,
    ZSTD_error_stage_wrong = 60,
    ZSTD_error_init_missing = 62,
    ZSTD_error_memory_allocation = 64,
    ZSTD_error_workSpace_tooSmall = 66,
    ZSTD_error_dstSize_tooSmall = 70,
    ZSTD_error_srcSize_wrong = 72,
    ZSTD_error_dstBuffer_null = 74,
    ZSTD_error_noForwardProgress_destFull = 80,
    ZSTD_error_noForwardProgress_inputEmpty = 82,
    ZSTD_error_frameIndex_tooLarge = 100,
    ZSTD_error_seekableIO = 102,
    ZSTD_error_dstBuffer_wrong = 104,
    ZSTD_error_srcBuffer_wrong = 105,
    ZSTD_error_sequenceProducer_failed = 106,
    ZSTD_error_externalSequences_invalid = 107,
    ZSTD_error_maxCode = 120,
#pragma warning restore CS1591
}

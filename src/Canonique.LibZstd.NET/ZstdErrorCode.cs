// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

namespace Canonique.LibZstd;

/// <summary>libzstd's error codes, with their values.</summary>
public enum ZstdErrorCode
{
    /// <summary>No error.</summary>
    None = 0,

    /// <summary>An error with no more specific code.</summary>
    Generic = 1,

    /// <summary>The input does not start like a zstd frame.</summary>
    PrefixUnknown = 10,

    /// <summary>The frame's format version is not supported.</summary>
    VersionUnsupported = 12,

    /// <summary>A frame parameter is not supported.</summary>
    FrameParameterUnsupported = 14,

    /// <summary>The frame needs a larger window than is allowed.</summary>
    FrameParameterWindowTooLarge = 16,

    /// <summary>The data is corrupted.</summary>
    CorruptionDetected = 20,

    /// <summary>The frame's checksum does not match its content.</summary>
    ChecksumWrong = 22,

    /// <summary>A literals header is malformed.</summary>
    LiteralsHeaderWrong = 24,

    /// <summary>The dictionary is corrupted.</summary>
    DictionaryCorrupted = 30,

    /// <summary>The frame needs another dictionary.</summary>
    DictionaryWrong = 32,

    /// <summary>A dictionary could not be made from the samples.</summary>
    DictionaryCreationFailed = 34,

    /// <summary>The parameter is not supported.</summary>
    ParameterUnsupported = 40,

    /// <summary>The parameters cannot be used together.</summary>
    ParameterCombinationUnsupported = 41,

    /// <summary>A parameter is out of its bounds.</summary>
    ParameterOutOfBound = 42,

    /// <summary>A table log is too large.</summary>
    TableLogTooLarge = 44,

    /// <summary>A symbol value is too large.</summary>
    MaxSymbolValueTooLarge = 46,

    /// <summary>A symbol value is too small.</summary>
    MaxSymbolValueTooSmall = 48,

    /// <summary>An uncompressed block cannot be produced.</summary>
    CannotProduceUncompressedBlock = 49,

    /// <summary>A stability condition was not kept.</summary>
    StabilityConditionNotRespected = 50,

    /// <summary>The operation does not fit the context's stage.</summary>
    StageWrong = 60,

    /// <summary>The context was not initialized.</summary>
    InitMissing = 62,

    /// <summary>Memory could not be allocated.</summary>
    MemoryAllocation = 64,

    /// <summary>The work space is too small.</summary>
    WorkSpaceTooSmall = 66,

    /// <summary>The destination is too small.</summary>
    DestinationSizeTooSmall = 70,

    /// <summary>The source size is wrong, or the input ends inside a frame.</summary>
    SourceSizeWrong = 72,

    /// <summary>The destination is null.</summary>
    DestinationBufferNull = 74,

    /// <summary>No progress: the destination is full.</summary>
    NoForwardProgressDestinationFull = 80,

    /// <summary>No progress: the input is empty.</summary>
    NoForwardProgressInputEmpty = 82,

    /// <summary>A frame index is too large.</summary>
    FrameIndexTooLarge = 100,

    /// <summary>An input or output error in seekable decompression.</summary>
    SeekableIO = 102,

    /// <summary>The destination buffer changed between calls.</summary>
    DestinationBufferWrong = 104,

    /// <summary>The source buffer changed between calls.</summary>
    SourceBufferWrong = 105,

    /// <summary>An external sequence producer failed.</summary>
    SequenceProducerFailed = 106,

    /// <summary>External sequences are invalid.</summary>
    ExternalSequencesInvalid = 107,
}

// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Canonique.InvokeLibZstd;
using Xunit;

namespace Canonique.InvokeLibZstd.Tests;

// The paths where P/Invoke goes wrong: structs passed and returned by value, callbacks, memory of the caller's.
public sealed unsafe class ExperimentalTests
{
    private const int Period = 4096;

    [Fact]
    public void CompressionParametersGoBothWaysByValue()
    {
        var chosen = LibZstd.ZSTD_getCParams(19, 0, 0);
        var all = LibZstd.ZSTD_getParams(19, 0, 0);
        Assert.Equal(chosen, all.cParams);
        Assert.Equal(1, all.fParams.contentSizeFlag);
        Assert.Equal(0, all.fParams.checksumFlag);
        Assert.Equal(0, all.fParams.noDictIDFlag);
        Assert.InRange(chosen.windowLog, 20u, (uint)LibZstd.ZSTD_WINDOWLOG_MAX);
        Assert.InRange(chosen.strategy, ZSTD_strategy.ZSTD_btopt, ZSTD_strategy.ZSTD_btultra2);
        Check(LibZstd.ZSTD_checkCParams(chosen));

        var wrong = chosen;
        wrong.minMatch = 99;
        Assert.Equal(ZSTD_ErrorCode.ZSTD_error_parameter_outOfBound, LibZstd.ZSTD_getErrorCode(LibZstd.ZSTD_checkCParams(wrong)));

        var fitted = LibZstd.ZSTD_adjustCParams(chosen, 513, 0);
        Assert.Equal((uint)LibZstd.ZSTD_WINDOWLOG_MIN, fitted.windowLog);
        Assert.Equal(chosen.strategy, fitted.strategy);
        Assert.Equal(chosen.targetLength, fitted.targetLength);
        Assert.True(LibZstd.ZSTD_estimateCCtxSize_usingCParams(chosen) > LibZstd.ZSTD_estimateCCtxSize_usingCParams(fitted));
        Assert.True(LibZstd.ZSTD_estimateCStreamSize_usingCParams(chosen) > LibZstd.ZSTD_estimateCCtxSize_usingCParams(chosen));

        var cctx = LibZstd.ZSTD_createCCtx();
        try
        {
            // Every field set by value is read back by name, so none arrives at another's place.
            var mine = new ZSTD_compressionParameters
            {
                windowLog = 17,
                chainLog = 15,
                hashLog = 16,
                searchLog = 3,
                minMatch = 5,
                targetLength = 33,
                strategy = ZSTD_strategy.ZSTD_lazy2,
            };
            Check(LibZstd.ZSTD_CCtx_setCParams(cctx, mine));
            Assert.Equal(17, Get(cctx, ZSTD_cParameter.ZSTD_c_windowLog));
            Assert.Equal(15, Get(cctx, ZSTD_cParameter.ZSTD_c_chainLog));
            Assert.Equal(16, Get(cctx, ZSTD_cParameter.ZSTD_c_hashLog));
            Assert.Equal(3, Get(cctx, ZSTD_cParameter.ZSTD_c_searchLog));
            Assert.Equal(5, Get(cctx, ZSTD_cParameter.ZSTD_c_minMatch));
            Assert.Equal(33, Get(cctx, ZSTD_cParameter.ZSTD_c_targetLength));
            Assert.Equal((int)ZSTD_strategy.ZSTD_lazy2, Get(cctx, ZSTD_cParameter.ZSTD_c_strategy));

            Check(LibZstd.ZSTD_CCtx_setFParams(cctx, new ZSTD_frameParameters { contentSizeFlag = 0, checksumFlag = 1, noDictIDFlag = 1 }));
            Assert.Equal(0, Get(cctx, ZSTD_cParameter.ZSTD_c_contentSizeFlag));
            Assert.Equal(1, Get(cctx, ZSTD_cParameter.ZSTD_c_checksumFlag));
            Assert.Equal(0, Get(cctx, ZSTD_cParameter.ZSTD_c_dictIDFlag));

            Check(LibZstd.ZSTD_CCtx_setParams(cctx, all));
            Assert.Equal((int)chosen.targetLength, Get(cctx, ZSTD_cParameter.ZSTD_c_targetLength));
            Assert.Equal(1, Get(cctx, ZSTD_cParameter.ZSTD_c_contentSizeFlag));
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
        }
    }

    [Fact]
    public void ACustomAllocatorGetsEveryAllocationBack()
    {
        var data = Repeating(64 * Period);
        var counts = default(Counts);
        var memory = new ZSTD_customMem { customAlloc = &Allocate, customFree = &Free, opaque = &counts };

        var cctx = LibZstd.ZSTD_createCCtx_advanced(memory);
        var dctx = LibZstd.ZSTD_createDCtx_advanced(memory);
        var cstream = LibZstd.ZSTD_createCStream_advanced(memory);
        var dstream = LibZstd.ZSTD_createDStream_advanced(memory);
        Assert.True(cctx != null && dctx != null && cstream != null && dstream != null);
        Assert.True(counts.Allocations >= 4);

        Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_nbWorkers, 2));
        var frame = Compress(cctx, data);
        Assert.Equal(data, Decompress(dctx, frame, data.Length));

        var cparams = LibZstd.ZSTD_getCParams(3, 0, Period);
        var settings = LibZstd.ZSTD_createCCtxParams();
        Check(LibZstd.ZSTD_CCtxParams_init(settings, 3));
        var before = counts.Allocations;
        fixed (byte* dict = data)
        {
            var cdict = LibZstd.ZSTD_createCDict_advanced(dict, Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy, ZSTD_dictContentType_e.ZSTD_dct_rawContent, cparams, memory);
            var second = LibZstd.ZSTD_createCDict_advanced2(dict, Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byRef, ZSTD_dictContentType_e.ZSTD_dct_rawContent, settings, memory);
            var ddict = LibZstd.ZSTD_createDDict_advanced(dict, Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy, ZSTD_dictContentType_e.ZSTD_dct_rawContent, memory);
            Assert.True(cdict != null && second != null && ddict != null);
            Assert.True(counts.Allocations >= before + 3);
            LibZstd.ZSTD_freeCDict(cdict);
            LibZstd.ZSTD_freeCDict(second);
            LibZstd.ZSTD_freeDDict(ddict);
        }

        LibZstd.ZSTD_freeCCtxParams(settings);
        LibZstd.ZSTD_freeCCtx(cctx);
        LibZstd.ZSTD_freeDCtx(dctx);
        LibZstd.ZSTD_freeCStream(cstream);
        LibZstd.ZSTD_freeDStream(dstream);
        Assert.Equal(counts.Allocations, counts.Frees);
    }

    [Fact]
    public void ASequenceProducerFindsTheMatches()
    {
        var data = Repeating(16 * Period);
        var state = default(ProducerState);
        var cctx = LibZstd.ZSTD_createCCtx();
        var dctx = LibZstd.ZSTD_createDCtx();
        try
        {
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_compressionLevel, 7));
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_validateSequences, 1));
            LibZstd.ZSTD_registerSequenceProducer(cctx, &state, &FindThePeriod);

            var matched = Compress(cctx, data);
            Assert.True(state.Calls > 0);
            Assert.Equal(7, state.Level);
            Assert.Equal((nuint)data.Length, state.Bytes);
            Assert.True(state.WindowSize >= (nuint)data.Length);
            Assert.InRange(matched.Length, Period, Period + 200);
            Assert.Equal(data, Decompress(dctx, matched, data.Length));

            // With no match found the repetition stays, which only this producer would leave.
            state.OnlyLiterals = true;
            var literals = Compress(cctx, data);
            Assert.True(literals.Length > data.Length / 2);
            Assert.Equal(data, Decompress(dctx, literals, data.Length));

            state.Fail = true;
            var refused = new byte[2 * data.Length];
            fixed (byte* src = data)
            fixed (byte* dst = refused)
            {
                var result = LibZstd.ZSTD_compress2(cctx, dst, (nuint)refused.Length, src, (nuint)data.Length);
                Assert.Equal(ZSTD_ErrorCode.ZSTD_error_sequenceProducer_failed, LibZstd.ZSTD_getErrorCode(result));
            }

            // A failed frame leaves the context inside it, where parameters cannot be set.
            Check(LibZstd.ZSTD_CCtx_reset(cctx, ZSTD_ResetDirective.ZSTD_reset_session_only));
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_enableSeqProducerFallback, 1));
            Assert.Equal(data, Decompress(dctx, Compress(cctx, data), data.Length));

            LibZstd.ZSTD_registerSequenceProducer(cctx, null, null);
            var calls = state.Calls;
            Compress(cctx, data);
            Assert.Equal(calls, state.Calls);
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeDCtx(dctx);
        }
    }

    [Fact]
    public void ASetOfParametersIsBuiltAndApplied()
    {
        var data = Repeating(8 * Period);
        var state = default(ProducerState);
        var settings = LibZstd.ZSTD_createCCtxParams();
        var cctx = LibZstd.ZSTD_createCCtx();
        try
        {
            Check(LibZstd.ZSTD_CCtxParams_init(settings, 5));
            Assert.Equal(5, Get(settings, ZSTD_cParameter.ZSTD_c_compressionLevel));
            Check(LibZstd.ZSTD_CCtxParams_init_advanced(settings, LibZstd.ZSTD_getParams(19, 0, 0)));
            Assert.Equal((int)LibZstd.ZSTD_getCParams(19, 0, 0).hashLog, Get(settings, ZSTD_cParameter.ZSTD_c_hashLog));
            Check(LibZstd.ZSTD_CCtxParams_reset(settings));
            Assert.Equal(0, Get(settings, ZSTD_cParameter.ZSTD_c_hashLog));

            Check(LibZstd.ZSTD_CCtxParams_setParameter(settings, ZSTD_cParameter.ZSTD_c_checksumFlag, 1));
            Assert.True(Check(LibZstd.ZSTD_estimateCCtxSize_usingCCtxParams(settings)) > 0);
            Assert.True(Check(LibZstd.ZSTD_estimateCStreamSize_usingCCtxParams(settings)) > 0);
            LibZstd.ZSTD_CCtxParams_registerSequenceProducer(settings, &state, &FindThePeriod);
            Check(LibZstd.ZSTD_CCtx_setParametersUsingCCtxParams(cctx, settings));

            var frame = Compress(cctx, data);
            Assert.True(state.Calls > 0);
            fixed (byte* src = frame)
            {
                ZSTD_FrameHeader header;
                Assert.Equal((nuint)0, LibZstd.ZSTD_getFrameHeader(&header, src, (nuint)frame.Length));
                Assert.Equal(1u, header.checksumFlag);
            }
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeCCtxParams(settings);
        }
    }

    [Fact]
    public void TwoContextsShareAThreadPool()
    {
        var data = Repeating(1024 * Period);
        var pool = LibZstd.ZSTD_createThreadPool(2);
        Assert.True(pool != null);
        var contexts = new[] { (nint)LibZstd.ZSTD_createCCtx(), (nint)LibZstd.ZSTD_createCCtx() };
        try
        {
            foreach (var context in contexts)
            {
                Check(LibZstd.ZSTD_CCtx_setParameter((ZSTD_CCtx*)context, ZSTD_cParameter.ZSTD_c_nbWorkers, 2));
                Check(LibZstd.ZSTD_CCtx_refThreadPool((ZSTD_CCtx*)context, pool));
            }

            Parallel.ForEach(contexts, context =>
            {
                var dctx = LibZstd.ZSTD_createDCtx();
                try
                {
                    for (var i = 0; i < 3; i++)
                    {
                        Assert.Equal(data, Decompress(dctx, Compress((ZSTD_CCtx*)context, data), data.Length));
                    }
                }
                finally
                {
                    LibZstd.ZSTD_freeDCtx(dctx);
                }
            });
        }
        finally
        {
            foreach (var context in contexts)
            {
                LibZstd.ZSTD_freeCCtx((ZSTD_CCtx*)context);
            }

            LibZstd.ZSTD_freeThreadPool(pool);
        }
    }

    [Fact]
    public void ContextsLiveInMemoryOfTheCaller()
    {
        var data = Repeating(8 * Period);
        var sizes = new[]
        {
            LibZstd.ZSTD_estimateCCtxSize(3),
            LibZstd.ZSTD_estimateDCtxSize(),
            LibZstd.ZSTD_estimateCStreamSize(3),
            LibZstd.ZSTD_estimateDStreamSize(1 << 21),
        };
        Assert.All(sizes, size => Assert.True(size > 0 && LibZstd.ZSTD_isError(size) == 0));
        var blocks = sizes.Select(size => (nint)NativeMemory.AlignedAlloc(size, 64)).ToArray();
        try
        {
            Assert.True(LibZstd.ZSTD_initStaticCCtx((void*)blocks[0], 16) == null);
            Assert.True(LibZstd.ZSTD_initStaticDCtx((void*)blocks[1], 16) == null);
            var cctx = LibZstd.ZSTD_initStaticCCtx((void*)blocks[0], sizes[0]);
            var dctx = LibZstd.ZSTD_initStaticDCtx((void*)blocks[1], sizes[1]);
            var cstream = LibZstd.ZSTD_initStaticCStream((void*)blocks[2], sizes[2]);
            var dstream = LibZstd.ZSTD_initStaticDStream((void*)blocks[3], sizes[3]);
            Assert.True(cctx != null && dctx != null && cstream != null && dstream != null);

            var frame = new byte[(int)LibZstd.ZSTD_compressBound((nuint)data.Length)];
            var back = new byte[data.Length];
            fixed (byte* src = data)
            fixed (byte* dst = frame)
            fixed (byte* again = back)
            {
                var size = Check(LibZstd.ZSTD_compressCCtx(cctx, dst, (nuint)frame.Length, src, (nuint)data.Length, 3));
                Assert.True(LibZstd.ZSTD_sizeof_CCtx(cctx) <= sizes[0]);
                Assert.Equal((nuint)data.Length, Check(LibZstd.ZSTD_decompressDCtx(dctx, again, (nuint)back.Length, dst, size)));
                Assert.Equal(data, back);

                Array.Clear(back);
                Check(LibZstd.ZSTD_CCtx_setParameter((ZSTD_CCtx*)cstream, ZSTD_cParameter.ZSTD_c_compressionLevel, 3));
                var input = new ZSTD_inBuffer { src = src, size = (nuint)data.Length };
                var output = new ZSTD_outBuffer { dst = dst, size = (nuint)frame.Length };
                Assert.Equal((nuint)0, Check(LibZstd.ZSTD_compressStream2((ZSTD_CCtx*)cstream, &output, &input, ZSTD_EndDirective.ZSTD_e_end)));
                input = new ZSTD_inBuffer { src = dst, size = output.pos };
                output = new ZSTD_outBuffer { dst = again, size = (nuint)back.Length };
                Assert.Equal((nuint)0, Check(LibZstd.ZSTD_decompressStream(dstream, &output, &input)));
                Assert.Equal(data, back);
            }
        }
        finally
        {
            foreach (var block in blocks)
            {
                NativeMemory.AlignedFree((void*)block);
            }
        }
    }

    [Fact]
    public void DictionariesLiveInMemoryOfTheCaller()
    {
        var data = Repeating(2 * Period);
        var cparams = LibZstd.ZSTD_getCParams(3, 0, Period);
        var cdictSize = LibZstd.ZSTD_estimateCDictSize_advanced(Period, cparams, ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy);
        var ddictSize = LibZstd.ZSTD_estimateDDictSize(Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy);
        Assert.True(LibZstd.ZSTD_estimateCDictSize(Period, 19) > LibZstd.ZSTD_estimateDDictSize(Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byRef));
        var cblock = NativeMemory.AlignedAlloc(cdictSize, 64);
        var dblock = NativeMemory.AlignedAlloc(ddictSize, 64);
        var cctx = LibZstd.ZSTD_createCCtx();
        var dctx = LibZstd.ZSTD_createDCtx();
        try
        {
            var frame = new byte[(int)LibZstd.ZSTD_compressBound(Period)];
            var back = new byte[Period];
            fixed (byte* src = data)
            fixed (byte* dst = frame)
            fixed (byte* again = back)
            {
                var cdict = LibZstd.ZSTD_initStaticCDict(cblock, cdictSize, src, Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy, ZSTD_dictContentType_e.ZSTD_dct_rawContent, cparams);
                var ddict = LibZstd.ZSTD_initStaticDDict(dblock, ddictSize, src, Period, ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy, ZSTD_dictContentType_e.ZSTD_dct_rawContent);
                Assert.True(cdict != null && ddict != null);
                var small = Check(LibZstd.ZSTD_compress_usingCDict(cctx, dst, (nuint)frame.Length, src, Period, cdict));
                Assert.True(small < 64);
                Assert.Equal((nuint)Period, Check(LibZstd.ZSTD_decompress_usingDDict(dctx, again, (nuint)back.Length, dst, small, ddict)));
                Assert.Equal(data[..Period], back);
            }
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeDCtx(dctx);
            NativeMemory.AlignedFree(cblock);
            NativeMemory.AlignedFree(dblock);
        }
    }

    [Fact]
    public void ASkippableFrameIsWrittenAndRead()
    {
        var note = "not for decompression"u8.ToArray();
        var data = Repeating(Period);
        var frame = new byte[1024 + data.Length];
        var back = new byte[note.Length];
        var cctx = LibZstd.ZSTD_createCCtx();
        try
        {
            fixed (byte* src = note)
            fixed (byte* dst = frame)
            fixed (byte* again = back)
            fixed (byte* content = data)
            {
                var skippable = Check(LibZstd.ZSTD_writeSkippableFrame(dst, (nuint)frame.Length, src, (nuint)note.Length, 5));
                Assert.Equal((nuint)(LibZstd.ZSTD_SKIPPABLEHEADERSIZE + note.Length), skippable);
                Assert.Equal(1u, LibZstd.ZSTD_isSkippableFrame(dst, skippable));
                Assert.Equal(1u, LibZstd.ZSTD_isFrame(dst, skippable));
                uint variant;
                Assert.Equal((nuint)note.Length, Check(LibZstd.ZSTD_readSkippableFrame(again, (nuint)back.Length, &variant, dst, skippable)));
                Assert.Equal(5u, variant);
                Assert.Equal(note, back);

                var size = skippable + Check(LibZstd.ZSTD_compress2(cctx, dst + skippable, (nuint)frame.Length - skippable, content, (nuint)data.Length));
                Assert.Equal(0u, LibZstd.ZSTD_isSkippableFrame(dst + skippable, size - skippable));
                Assert.Equal((ulong)data.Length, LibZstd.ZSTD_findDecompressedSize(dst, size));
                Assert.True(LibZstd.ZSTD_decompressBound(dst, size) >= (ulong)data.Length);
                Assert.InRange((int)Check(LibZstd.ZSTD_frameHeaderSize(dst + skippable, size - skippable)),
                    LibZstd.ZSTD_FRAMEHEADERSIZE_MIN(ZSTD_format_e.ZSTD_f_zstd1), LibZstd.ZSTD_FRAMEHEADERSIZE_MAX);
            }
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
        }
    }

    [Fact]
    public void AFrameWithoutTheMagicNumberNeedsToBeAnnounced()
    {
        var data = Repeating(4 * Period);
        var cctx = LibZstd.ZSTD_createCCtx();
        var dctx = LibZstd.ZSTD_createDCtx();
        try
        {
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_format, (int)ZSTD_format_e.ZSTD_f_zstd1_magicless));
            var frame = Compress(cctx, data);
            var back = new byte[data.Length];
            fixed (byte* src = frame)
            fixed (byte* dst = back)
            {
                Assert.Equal(0u, LibZstd.ZSTD_isFrame(src, (nuint)frame.Length));
                Assert.Equal(ZSTD_ErrorCode.ZSTD_error_prefix_unknown,
                    LibZstd.ZSTD_getErrorCode(LibZstd.ZSTD_decompressDCtx(dctx, dst, (nuint)back.Length, src, (nuint)frame.Length)));

                ZSTD_FrameHeader header;
                Assert.Equal((nuint)0, LibZstd.ZSTD_getFrameHeader_advanced(&header, src, (nuint)frame.Length, ZSTD_format_e.ZSTD_f_zstd1_magicless));
                Assert.Equal((ulong)data.Length, header.frameContentSize);

                Check(LibZstd.ZSTD_DCtx_setParameter(dctx, ZSTD_dParameter.ZSTD_d_format, (int)ZSTD_format_e.ZSTD_f_zstd1_magicless));
                int format;
                Check(LibZstd.ZSTD_DCtx_getParameter(dctx, ZSTD_dParameter.ZSTD_d_format, &format));
                Assert.Equal((int)ZSTD_format_e.ZSTD_f_zstd1_magicless, format);
                Check(LibZstd.ZSTD_DCtx_setMaxWindowSize(dctx, 1 << 20));

                nuint written = 0;
                nuint read = 0;
                Assert.Equal((nuint)0, Check(LibZstd.ZSTD_decompressStream_simpleArgs(dctx, dst, (nuint)back.Length, &written, src, (nuint)frame.Length, &read)));
                Assert.Equal((nuint)data.Length, written);
                Assert.Equal((nuint)frame.Length, read);
            }

            Assert.Equal(data, back);
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeDCtx(dctx);
        }
    }

    [Fact]
    public void AFrameIsMadeFromSequencesOfTheCaller()
    {
        var data = Repeating(3 * Period);
        ZSTD_Sequence[] sequences = [new() { offset = Period, litLength = Period, matchLength = 2 * Period }, default];
        var cctx = LibZstd.ZSTD_createCCtx();
        var dctx = LibZstd.ZSTD_createDCtx();
        try
        {
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_blockDelimiters, (int)ZSTD_SequenceFormat_e.ZSTD_sf_explicitBlockDelimiters));
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_repcodeResolution, (int)ZSTD_ParamSwitch_e.ZSTD_ps_disable));
            Assert.True(LibZstd.ZSTD_sequenceBound((nuint)data.Length) >= (nuint)sequences.Length);

            var frame = new byte[(int)LibZstd.ZSTD_compressBound((nuint)data.Length)];
            var literals = new byte[Period + 8];
            data.AsSpan(0, Period).CopyTo(literals);
            fixed (byte* src = data)
            fixed (byte* dst = frame)
            fixed (byte* lit = literals)
            fixed (ZSTD_Sequence* seqs = sequences)
            {
                Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_validateSequences, 1));
                var size = Check(LibZstd.ZSTD_compressSequences(cctx, dst, (nuint)frame.Length, seqs, (nuint)sequences.Length, src, (nuint)data.Length));
                Assert.InRange((int)size, Period, Period + 100);
                Assert.Equal(data, Decompress(dctx, frame.AsSpan(0, (int)size).ToArray(), data.Length));

                // ZSTD_compressSequences leaves the context inside its frame.
                Check(LibZstd.ZSTD_CCtx_reset(cctx, ZSTD_ResetDirective.ZSTD_reset_session_only));
                Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_validateSequences, 0));
                Array.Clear(frame);
                size = Check(LibZstd.ZSTD_compressSequencesAndLiterals(cctx, dst, (nuint)frame.Length, seqs, (nuint)sequences.Length, lit, Period, (nuint)literals.Length, (nuint)data.Length));
                Assert.Equal(data, Decompress(dctx, frame.AsSpan(0, (int)size).ToArray(), data.Length));
            }

            // Merged, the delimiter's literals go to the next sequence and the delimiter goes.
            ZSTD_Sequence[] delimited = [new() { litLength = 3 }, new() { offset = 8, litLength = 2, matchLength = 9 }];
            fixed (ZSTD_Sequence* seqs = delimited)
            {
                Assert.Equal((nuint)1, LibZstd.ZSTD_mergeBlockDelimiters(seqs, (nuint)delimited.Length));
            }

            Assert.Equal(5u, delimited[0].litLength);
            Assert.Equal(9u, delimited[0].matchLength);
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeDCtx(dctx);
        }
    }

    [Fact]
    public void AFrameIsDecompressedInPlaceWithinItsMargin()
    {
        var data = Repeating(100 * Period);
        var cctx = LibZstd.ZSTD_createCCtx();
        try
        {
            Check(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_checksumFlag, 1));
            var frame = Compress(cctx, data);
            nuint margin;
            fixed (byte* src = frame)
            {
                margin = Check(LibZstd.ZSTD_decompressionMargin(src, (nuint)frame.Length));
            }

            Assert.True(margin <= LibZstd.ZSTD_DECOMPRESSION_MARGIN((nuint)data.Length, LibZstd.ZSTD_BLOCKSIZE_MAX));
            var buffer = new byte[data.Length + (int)margin];
            var start = buffer.Length - frame.Length;
            frame.CopyTo(buffer, start);
            fixed (byte* all = buffer)
            {
                Assert.Equal((nuint)data.Length, Check(LibZstd.ZSTD_decompress(all, (nuint)buffer.Length, all + start, (nuint)frame.Length)));
            }

            Assert.Equal(data, buffer.AsSpan(0, data.Length).ToArray());
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
        }
    }

    [Fact]
    public void AFrameSaysHowFarItHasCome()
    {
        var data = Repeating(100 * Period);
        var frame = new byte[(int)LibZstd.ZSTD_compressBound((nuint)data.Length)];
        var cctx = LibZstd.ZSTD_createCCtx();
        try
        {
            fixed (byte* src = data)
            fixed (byte* dst = frame)
            {
                nuint written = 0;
                nuint read = 0;
                Check(LibZstd.ZSTD_compressStream2_simpleArgs(cctx, dst, (nuint)frame.Length, &written, src, (nuint)data.Length, &read, ZSTD_EndDirective.ZSTD_e_flush));
                var progression = LibZstd.ZSTD_getFrameProgression(cctx);
                Assert.Equal((ulong)data.Length, progression.ingested);
                Assert.Equal((ulong)data.Length, progression.consumed);
                Assert.Equal((ulong)written, progression.produced);
                Assert.Equal((ulong)written, progression.flushed);
                Assert.Equal(0u, progression.currentJobID);
                Assert.Equal(0u, progression.nbActiveWorkers);
                Assert.Equal((nuint)0, LibZstd.ZSTD_toFlushNow(cctx));
            }
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
        }
    }

    [Fact]
    public void AFrameIsDecompressedWithoutBuffersOfLibZstds()
    {
        var data = Repeating(80 * Period);
        var cctx = LibZstd.ZSTD_createCCtx();
        var dctx = LibZstd.ZSTD_createDCtx();
        try
        {
            var frame = Compress(cctx, data);
            var back = new byte[data.Length];
            var read = 0;
            var written = 0;
            var kinds = 0;
            Assert.True(LibZstd.ZSTD_decodingBufferSize_min(1 << 20, (ulong)data.Length) >= (nuint)data.Length);
            Check(LibZstd.ZSTD_decompressBegin(dctx));
            fixed (byte* src = frame)
            fixed (byte* dst = back)
            {
                for (var next = LibZstd.ZSTD_nextSrcSizeToDecompress(dctx); next != 0; next = LibZstd.ZSTD_nextSrcSizeToDecompress(dctx))
                {
                    kinds |= 1 << (int)LibZstd.ZSTD_nextInputType(dctx);
                    written += (int)Check(LibZstd.ZSTD_decompressContinue(dctx, dst + written, (nuint)(back.Length - written), src + read, next));
                    read += (int)next;
                }
            }

            Assert.Equal(frame.Length, read);
            Assert.Equal(data, back);
            Assert.NotEqual(0, kinds & (1 << (int)ZSTD_nextInputType_e.ZSTDnit_frameHeader));
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeDCtx(dctx);
        }
    }

    // The ID sits at the end of a struct passed by value, after a double: it arrives only if the layout is C's.
    [Fact]
    public void EveryDictionaryBuilderTakesItsParameters()
    {
        var samples = Enumerable.Range(0, 1000)
            .Select(i => Encoding.UTF8.GetBytes($"{{\"id\":{i},\"name\":\"item {i * 7919 % 1000}\",\"kind\":\"{(i % 3 == 0 ? "alpha" : "beta")}\",\"ok\":true,\"tags\":[\"a{i % 11}\",\"b{i % 13}\"]}}"))
            .ToArray();
        var joined = samples.SelectMany(sample => sample).ToArray();
        var sizes = samples.Select(sample => (nuint)sample.Length).ToArray();
        var dictionary = new byte[4096];
        var zParams = new ZDICT_params_t { compressionLevel = 6, dictID = 123456 };
        fixed (byte* dict = dictionary)
        fixed (byte* all = joined)
        fixed (nuint* each = sizes)
        {
            var capacity = (nuint)dictionary.Length;
            var count = (uint)samples.Length;

            var cover = new ZDICT_cover_params_t { k = 64, d = 8, splitPoint = 1.0, zParams = zParams };
            Built(dict, LibZstd.ZDICT_trainFromBuffer_cover(dict, capacity, all, each, count, cover));
            var fast = new ZDICT_fastCover_params_t { k = 64, d = 8, f = 16, accel = 1, splitPoint = 1.0, zParams = zParams };
            Built(dict, LibZstd.ZDICT_trainFromBuffer_fastCover(dict, capacity, all, each, count, fast));
            var legacy = new ZDICT_legacy_params_t { selectivityLevel = 5, zParams = zParams };
            Built(dict, LibZstd.ZDICT_trainFromBuffer_legacy(dict, capacity, all, each, count, legacy));

            var best = new ZDICT_cover_params_t { d = 8, steps = 4, zParams = zParams };
            Built(dict, LibZstd.ZDICT_optimizeTrainFromBuffer_cover(dict, capacity, all, each, count, &best));
            Assert.True(best.k > 0);
            Assert.Equal(8u, best.d);
            var bestFast = new ZDICT_fastCover_params_t { d = 8, steps = 4, zParams = zParams };
            Built(dict, LibZstd.ZDICT_optimizeTrainFromBuffer_fastCover(dict, capacity, all, each, count, &bestFast));
            Assert.True(bestFast.k > 0);
            Assert.True(bestFast.f > 0);
        }
    }

    private static void Built(byte* dictionary, nuint size)
    {
        Assert.True(LibZstd.ZDICT_isError(size) == 0, Marshal.PtrToStringUTF8((nint)LibZstd.ZDICT_getErrorName(size)));
        Assert.Equal(123456u, LibZstd.ZDICT_getDictID(dictionary, size));
    }

    // Random bytes that come again every Period: they compress only when the matches are found.
    private static byte[] Repeating(int length)
    {
        var period = new byte[Period];
        new Random(1).NextBytes(period);
        var data = new byte[length];
        for (var i = 0; i < length; i += Period)
        {
            period.AsSpan(0, Math.Min(Period, length - i)).CopyTo(data.AsSpan(i));
        }

        return data;
    }

    private static nuint Check(nuint result)
    {
        Assert.True(LibZstd.ZSTD_isError(result) == 0, Marshal.PtrToStringUTF8((nint)LibZstd.ZSTD_getErrorName(result)));
        return result;
    }

    private static byte[] Compress(ZSTD_CCtx* cctx, byte[] data)
    {
        var frame = new byte[(int)LibZstd.ZSTD_compressBound((nuint)data.Length)];
        fixed (byte* src = data)
        fixed (byte* dst = frame)
        {
            var size = Check(LibZstd.ZSTD_compress2(cctx, dst, (nuint)frame.Length, src, (nuint)data.Length));
            return frame.AsSpan(0, (int)size).ToArray();
        }
    }

    private static byte[] Decompress(ZSTD_DCtx* dctx, byte[] frame, int length)
    {
        var data = new byte[length];
        fixed (byte* src = frame)
        fixed (byte* dst = data)
        {
            Assert.Equal((nuint)length, Check(LibZstd.ZSTD_decompressDCtx(dctx, dst, (nuint)length, src, (nuint)frame.Length)));
        }

        return data;
    }

    private static int Get(ZSTD_CCtx* cctx, ZSTD_cParameter parameter)
    {
        int value;
        Check(LibZstd.ZSTD_CCtx_getParameter(cctx, parameter, &value));
        return value;
    }

    private static int Get(ZSTD_CCtx_params* settings, ZSTD_cParameter parameter)
    {
        int value;
        Check(LibZstd.ZSTD_CCtxParams_getParameter(settings, parameter, &value));
        return value;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Allocate(void* opaque, nuint size)
    {
        Interlocked.Increment(ref ((Counts*)opaque)->Allocations);
        return NativeMemory.Alloc(size);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Free(void* opaque, void* address)
    {
        Interlocked.Increment(ref ((Counts*)opaque)->Frees);
        NativeMemory.Free(address);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint FindThePeriod(void* state, ZSTD_Sequence* sequences, nuint capacity, void* src, nuint srcSize, void* dict, nuint dictSize, int level, nuint windowSize)
    {
        var producer = (ProducerState*)state;
        producer->Calls++;
        producer->Level = level;
        producer->WindowSize = windowSize;
        producer->Bytes += srcSize;
        if (producer->Fail || capacity < 2 || dict != null || dictSize != 0 || src == null)
        {
            return LibZstd.ZSTD_SEQUENCE_PRODUCER_ERROR;
        }

        if (producer->OnlyLiterals || srcSize <= Period)
        {
            sequences[0] = new ZSTD_Sequence { litLength = (uint)srcSize };
            return 1;
        }

        sequences[0] = new ZSTD_Sequence { offset = Period, litLength = Period, matchLength = (uint)srcSize - Period };
        sequences[1] = default;
        return 2;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Counts
    {
        public int Allocations;
        public int Frees;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProducerState
    {
        public int Calls;
        public int Level;
        public nuint WindowSize;
        public nuint Bytes;
        public bool Fail;
        public bool OnlyLiterals;
    }
}

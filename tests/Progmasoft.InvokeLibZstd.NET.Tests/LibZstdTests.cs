// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Progmasoft.InvokeLibZstd;
using Xunit;

namespace Progmasoft.InvokeLibZstd.Tests;

public sealed unsafe class LibZstdTests
{
    [Fact]
    public void TheLoadedLibZstdIsTheOneTheDeclarationsAreFor()
    {
        Assert.Equal((uint)LibZstd.ZSTD_VERSION_NUMBER, LibZstd.ZSTD_versionNumber());
        Assert.Equal($"{LibZstd.ZSTD_VERSION_MAJOR}.{LibZstd.ZSTD_VERSION_MINOR}.{LibZstd.ZSTD_VERSION_RELEASE}",
            Marshal.PtrToStringUTF8((nint)LibZstd.ZSTD_versionString()));
        Assert.Equal(LibZstd.ZSTD_CLEVEL_DEFAULT, LibZstd.ZSTD_defaultCLevel());
        Assert.True(LibZstd.ZSTD_minCLevel() < 0);
        Assert.Equal(22, LibZstd.ZSTD_maxCLevel());
    }

    [Fact]
    public void AFrameGoesThereAndBack()
    {
        var text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Zstandard, from .NET. ", 200)));
        var bound = LibZstd.ZSTD_compressBound((nuint)text.Length);
        var compressed = new byte[(int)bound];
        nuint size;
        fixed (byte* src = text)
        fixed (byte* dst = compressed)
        {
            size = LibZstd.ZSTD_compress(dst, bound, src, (nuint)text.Length, 19);
        }

        Assert.Equal(0u, LibZstd.ZSTD_isError(size));
        Assert.True((int)size < text.Length / 10);

        var back = new byte[text.Length];
        fixed (byte* src = compressed)
        fixed (byte* dst = back)
        {
            Assert.Equal((ulong)text.Length, LibZstd.ZSTD_getFrameContentSize(src, size));
            ZSTD_FrameHeader header;
            Assert.Equal((nuint)0, LibZstd.ZSTD_getFrameHeader(&header, src, size));
            Assert.Equal(ZSTD_FrameType_e.ZSTD_frame, header.frameType);
            Assert.Equal((ulong)text.Length, header.frameContentSize);
            Assert.Equal((nuint)text.Length, LibZstd.ZSTD_decompress(dst, (nuint)back.Length, src, size));
        }

        Assert.Equal(text, back);
    }

    [Fact]
    public void AnErrorSaysWhatItIs()
    {
        var garbage = "not a frame"u8.ToArray();
        var back = new byte[64];
        nuint result;
        fixed (byte* src = garbage)
        fixed (byte* dst = back)
        {
            result = LibZstd.ZSTD_decompress(dst, (nuint)back.Length, src, (nuint)garbage.Length);
        }

        Assert.Equal(1u, LibZstd.ZSTD_isError(result));
        Assert.Equal(ZSTD_ErrorCode.ZSTD_error_prefix_unknown, LibZstd.ZSTD_getErrorCode(result));
        Assert.Equal("Unknown frame descriptor", Marshal.PtrToStringUTF8((nint)LibZstd.ZSTD_getErrorName(result)));
        Assert.Equal("Unknown frame descriptor",
            Marshal.PtrToStringUTF8((nint)LibZstd.ZSTD_getErrorString(ZSTD_ErrorCode.ZSTD_error_prefix_unknown)));
    }

    [Fact]
    public void AStreamWithAContextAndParametersWorks()
    {
        var text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("streamed ", 5000)));
        var cctx = LibZstd.ZSTD_createCCtx();
        var dctx = LibZstd.ZSTD_createDCtx();
        try
        {
            Assert.Equal(0u, LibZstd.ZSTD_isError(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_checksumFlag, 1)));
            Assert.Equal(0u, LibZstd.ZSTD_isError(LibZstd.ZSTD_CCtx_setParameter(cctx, ZSTD_cParameter.ZSTD_c_nbWorkers, 2)));
            var bounds = LibZstd.ZSTD_cParam_getBounds(ZSTD_cParameter.ZSTD_c_compressionLevel);
            Assert.Equal(0u, LibZstd.ZSTD_isError(bounds.error));
            Assert.Equal(LibZstd.ZSTD_maxCLevel(), bounds.upperBound);

            var compressed = new byte[(int)LibZstd.ZSTD_compressBound((nuint)text.Length)];
            nuint written;
            fixed (byte* src = text)
            fixed (byte* dst = compressed)
            {
                var input = new ZSTD_inBuffer { src = src, size = (nuint)text.Length };
                var output = new ZSTD_outBuffer { dst = dst, size = (nuint)compressed.Length };
                nuint left;
                do
                {
                    left = LibZstd.ZSTD_compressStream2(cctx, &output, &input, ZSTD_EndDirective.ZSTD_e_end);
                    Assert.Equal(0u, LibZstd.ZSTD_isError(left));
                }
                while (left != 0);

                written = output.pos;
            }

            var back = new byte[text.Length];
            fixed (byte* src = compressed)
            fixed (byte* dst = back)
            {
                var input = new ZSTD_inBuffer { src = src, size = written };
                var output = new ZSTD_outBuffer { dst = dst, size = (nuint)back.Length };
                var result = LibZstd.ZSTD_decompressStream((ZSTD_DStream*)dctx, &output, &input);
                Assert.Equal((nuint)0, result);
                Assert.Equal((nuint)text.Length, output.pos);
            }

            Assert.Equal(text, back);
            Assert.True(LibZstd.ZSTD_sizeof_CCtx(cctx) > 0);
        }
        finally
        {
            LibZstd.ZSTD_freeCCtx(cctx);
            LibZstd.ZSTD_freeDCtx(dctx);
        }
    }

    [Fact]
    public void ADictionaryIsTrainedAndUsed()
    {
        var samples = Enumerable.Range(0, 500)
            .Select(i => Encoding.UTF8.GetBytes($"{{\"id\":{i},\"name\":\"item {i}\",\"kind\":\"{(i % 3 == 0 ? "alpha" : "beta")}\",\"ok\":true}}"))
            .ToArray();
        var joined = samples.SelectMany(sample => sample).ToArray();
        var sizes = samples.Select(sample => (nuint)sample.Length).ToArray();
        var dictionary = new byte[4096];
        nuint dictSize;
        fixed (byte* dict = dictionary)
        fixed (byte* all = joined)
        fixed (nuint* each = sizes)
        {
            dictSize = LibZstd.ZDICT_trainFromBuffer(dict, (nuint)dictionary.Length, all, each, (uint)samples.Length);
            Assert.Equal(0u, LibZstd.ZDICT_isError(dictSize));
            Assert.NotEqual(0u, LibZstd.ZDICT_getDictID(dict, dictSize));
        }

        var one = samples[7];
        var compressed = new byte[256];
        var back = new byte[one.Length];
        fixed (byte* dict = dictionary)
        fixed (byte* src = one)
        fixed (byte* dst = compressed)
        fixed (byte* again = back)
        {
            var cdict = LibZstd.ZSTD_createCDict(dict, dictSize, 3);
            var ddict = LibZstd.ZSTD_createDDict(dict, dictSize);
            var cctx = LibZstd.ZSTD_createCCtx();
            var dctx = LibZstd.ZSTD_createDCtx();
            try
            {
                var size = LibZstd.ZSTD_compress_usingCDict(cctx, dst, (nuint)compressed.Length, src, (nuint)one.Length, cdict);
                Assert.Equal(0u, LibZstd.ZSTD_isError(size));
                Assert.Equal(LibZstd.ZSTD_getDictID_fromCDict(cdict), LibZstd.ZSTD_getDictID_fromFrame(dst, size));
                Assert.Equal((nuint)one.Length, LibZstd.ZSTD_decompress_usingDDict(dctx, again, (nuint)back.Length, dst, size, ddict));
            }
            finally
            {
                LibZstd.ZSTD_freeCCtx(cctx);
                LibZstd.ZSTD_freeDCtx(dctx);
                LibZstd.ZSTD_freeCDict(cdict);
                LibZstd.ZSTD_freeDDict(ddict);
            }
        }

        Assert.Equal(one, back);
    }

    // Every function of the stable part of the headers has a declaration, so a new libzstd cannot slip past.
    [Fact]
    public void EveryStableFunctionIsDeclared()
    {
        // native/include holds the release's headers; native/Makefile checks they are.
        var lib = Path.Combine(RepoRoot(), "native", "include");
        var declared = typeof(LibZstd).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.GetCustomAttribute<DllImportAttribute>() is not null)
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);

        var expected = Functions(Path.Combine(lib, "zstd.h"), "ZSTDLIB_API", "ZSTD_H_ZSTD_STATIC_LINKING_ONLY")
            .Concat(Functions(Path.Combine(lib, "zdict.h"), "ZDICTLIB_API", "ZDICT_STATIC_LINKING_ONLY"))
            .Concat(Functions(Path.Combine(lib, "zstd_errors.h"), "ZSTDERRORLIB_API", null))
            .ToList();
        Assert.Equal(78, expected.Count);
        Assert.Equal(expected.Order(StringComparer.Ordinal), declared.Order(StringComparer.Ordinal));
    }

    // The names of the functions declared with the API macro before the static-linking-only part begins.
    private static string[] Functions(string header, string macro, string? stableEnd)
    {
        var text = File.ReadAllText(header);
        if (stableEnd is not null)
        {
            var end = text.IndexOf("#if defined(" + (stableEnd.StartsWith("ZSTD_H", StringComparison.Ordinal) ? "ZSTD_STATIC_LINKING_ONLY) && !defined(" + stableEnd : stableEnd), StringComparison.Ordinal);
            var last = text.LastIndexOf("#if defined(ZSTD_STATIC_LINKING_ONLY) && !defined(ZSTD_H_ZSTD_STATIC_LINKING_ONLY)", StringComparison.Ordinal);
            end = stableEnd.StartsWith("ZSTD_H", StringComparison.Ordinal) ? last : end;
            text = text[..end];
        }

        text = Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline, TimeSpan.FromSeconds(5));
        return Regex.Matches(text, @"^" + macro + @"\s+[^;(]*?\b(Z(?:STD|DICT)_\w+)\s*\(", RegexOptions.Multiline, TimeSpan.FromSeconds(5))
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static string RepoRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "global.json")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("the repository root is not above the tests");
    }
}

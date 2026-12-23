// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.IO;
using System.Linq;
using System.Text;
using Canonique.InvokeLibZstd;
using Canonique.LibZstd;
using Xunit;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd.Tests;

public sealed class ZstdOptionsTests
{
    private static readonly byte[] Text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 3000).Select(i => $"line {i % 97}: zstandard from .NET\n")));

    private static readonly byte[][] Samples = [.. Enumerable.Range(0, 500).Select(i => Record(i))];

    private static byte[] Record(int i)
        => Encoding.UTF8.GetBytes($"{{\"id\":{i},\"name\":\"item {i * 7919 % 1000}\",\"kind\":\"{(i % 3 == 0 ? "alpha" : "beta")}\",\"ok\":true,\"tags\":[\"a{i % 11}\",\"b{i % 13}\"]}}");

    private static unsafe int Reached(ZstdCompressionOptions options, ZSTD_cParameter parameter)
    {
        using var context = ZstdCompressor.Configure(options);
        int value;
        Assert.Equal((nuint)0, Lib.ZSTD_CCtx_getParameter(context.Pointer, parameter, &value));
        return value;
    }

    private static readonly ZstdCompressionOptions EveryOption = new()
    {
        Level = 5,
        Checksum = true,
        WriteContentSize = false,
        WriteDictionaryId = false,
        Workers = 2,
        WindowLog = 20,
        HashLog = 17,
        ChainLog = 16,
        SearchLog = 3,
        MinMatchLength = 6,
        TargetLength = 48,
        Strategy = ZstdStrategy.Lazy2,
        TargetCompressedBlockSize = 2000,
        LongDistanceMatching = true,
        LongDistanceHashLog = 15,
        LongDistanceMinMatchLength = 80,
        LongDistanceBucketSizeLog = 4,
        LongDistanceHashRateLog = 8,
        JobSize = 1 << 20,
        OverlapLog = 7,
    };

    private static readonly (ZSTD_cParameter Parameter, int Value)[] Expected =
    [
        (ZSTD_cParameter.ZSTD_c_compressionLevel, 5),
        (ZSTD_cParameter.ZSTD_c_checksumFlag, 1),
        (ZSTD_cParameter.ZSTD_c_contentSizeFlag, 0),
        (ZSTD_cParameter.ZSTD_c_dictIDFlag, 0),
        (ZSTD_cParameter.ZSTD_c_nbWorkers, 2),
        (ZSTD_cParameter.ZSTD_c_windowLog, 20),
        (ZSTD_cParameter.ZSTD_c_hashLog, 17),
        (ZSTD_cParameter.ZSTD_c_chainLog, 16),
        (ZSTD_cParameter.ZSTD_c_searchLog, 3),
        (ZSTD_cParameter.ZSTD_c_minMatch, 6),
        (ZSTD_cParameter.ZSTD_c_targetLength, 48),
        (ZSTD_cParameter.ZSTD_c_strategy, 5),
        (ZSTD_cParameter.ZSTD_c_targetCBlockSize, 2000),
        (ZSTD_cParameter.ZSTD_c_enableLongDistanceMatching, 1),
        (ZSTD_cParameter.ZSTD_c_ldmHashLog, 15),
        (ZSTD_cParameter.ZSTD_c_ldmMinMatch, 80),
        (ZSTD_cParameter.ZSTD_c_ldmBucketSizeLog, 4),
        (ZSTD_cParameter.ZSTD_c_ldmHashRateLog, 8),
        (ZSTD_cParameter.ZSTD_c_jobSize, 1 << 20),
        (ZSTD_cParameter.ZSTD_c_overlapLog, 7),
    ];

    // Each option at a value of its own, read back from the context libzstd compresses with.
    [Fact]
    public void EveryOptionReachesLibZstd()
    {
        Assert.All(Expected, pair => Assert.Equal((pair.Parameter, pair.Value), (pair.Parameter, Reached(EveryOption, pair.Parameter))));

        // Every stable parameter of libzstd has its option, so none is missing from the list above.
        var stable = Enum.GetNames<ZSTD_cParameter>()
            .Where(name => !name.Contains("experimental", StringComparison.Ordinal))
            .Select(Enum.Parse<ZSTD_cParameter>)
            .Where(value => (int)value is >= 100 and < 500 && (int)value != 10)
            .Distinct();
        Assert.Equal(stable.Order(), Expected.Select(pair => pair.Parameter).Order());

        using var compressor = new ZstdCompressor(EveryOption);
        using var decompressor = new ZstdDecompressor();
        var data = Enumerable.Repeat(Text, 40).SelectMany(bytes => bytes).ToArray();
        Assert.Equal(data, decompressor.Decompress(compressor.Compress(data)));
    }

    [Fact]
    public void AnOptionNotSetIsLeftToLibZstd()
    {
        var options = new ZstdCompressionOptions();
        Assert.True(options.WriteContentSize);
        Assert.True(options.WriteDictionaryId);
        Assert.Equal(ZstdStrategy.Default, options.Strategy);
        Assert.Equal(1, Reached(options, ZSTD_cParameter.ZSTD_c_contentSizeFlag));
        Assert.Equal(1, Reached(options, ZSTD_cParameter.ZSTD_c_dictIDFlag));
        Assert.All(
            [
                ZSTD_cParameter.ZSTD_c_hashLog, ZSTD_cParameter.ZSTD_c_chainLog, ZSTD_cParameter.ZSTD_c_searchLog,
                ZSTD_cParameter.ZSTD_c_minMatch, ZSTD_cParameter.ZSTD_c_targetLength, ZSTD_cParameter.ZSTD_c_strategy,
                ZSTD_cParameter.ZSTD_c_targetCBlockSize, ZSTD_cParameter.ZSTD_c_enableLongDistanceMatching,
                ZSTD_cParameter.ZSTD_c_ldmHashLog, ZSTD_cParameter.ZSTD_c_ldmMinMatch, ZSTD_cParameter.ZSTD_c_ldmBucketSizeLog,
                ZSTD_cParameter.ZSTD_c_ldmHashRateLog, ZSTD_cParameter.ZSTD_c_jobSize, ZSTD_cParameter.ZSTD_c_overlapLog,
            ],
            parameter => Assert.Equal((parameter, 0), (parameter, Reached(options, parameter))));
    }

    [Theory]
    [InlineData(nameof(ZstdCompressionOptions.HashLog), 6, 30)]
    [InlineData(nameof(ZstdCompressionOptions.ChainLog), 6, 30)]
    [InlineData(nameof(ZstdCompressionOptions.SearchLog), 1, 30)]
    [InlineData(nameof(ZstdCompressionOptions.MinMatchLength), 3, 7)]
    [InlineData(nameof(ZstdCompressionOptions.TargetLength), 1, 131072)]
    [InlineData(nameof(ZstdCompressionOptions.TargetCompressedBlockSize), 1340, 131072)]
    [InlineData(nameof(ZstdCompressionOptions.LongDistanceHashLog), 6, 30)]
    [InlineData(nameof(ZstdCompressionOptions.LongDistanceMinMatchLength), 4, 4096)]
    [InlineData(nameof(ZstdCompressionOptions.LongDistanceBucketSizeLog), 1, 8)]
    [InlineData(nameof(ZstdCompressionOptions.LongDistanceHashRateLog), 1, 25)]
    [InlineData(nameof(ZstdCompressionOptions.JobSize), 1, 1 << 30)]
    [InlineData(nameof(ZstdCompressionOptions.OverlapLog), 1, 9)]
    public void TheNumbersAreCheckedAgainstLibZstd(string name, int smallest, int largest)
    {
        var property = typeof(ZstdCompressionOptions).GetProperty(name)!;
        void Set(int value) => property.GetSetMethod()!.Invoke(new ZstdCompressionOptions(), [value]);
        void Refused(int value)
        {
            var thrown = Assert.Throws<System.Reflection.TargetInvocationException>(() => Set(value));
            Assert.IsType<ArgumentOutOfRangeException>(thrown.InnerException);
        }

        // A compressor takes them, without workers too.
        using var compressor = new ZstdCompressor(new ZstdCompressionOptions { JobSize = 1, OverlapLog = 9 });
        Assert.Equal(Text, Zstd.Decompress(compressor.Compress(Text)));
        Set(0);
        Set(smallest);
        Set(largest);
        Refused(-1);
        Refused(largest + 1);
        if (smallest > 1)
        {
            Refused(smallest - 1);
        }
    }

    [Fact]
    public void TheStrategiesAreLibZstds()
    {
        Assert.Equal(Enum.GetValues<ZSTD_strategy>().Select(value => (int)value).Prepend(0), Enum.GetValues<ZstdStrategy>().Select(value => (int)value));
        foreach (var strategy in Enum.GetValues<ZstdStrategy>())
        {
            using var compressor = new ZstdCompressor(new ZstdCompressionOptions { Strategy = strategy });
            Assert.Equal(Text, Zstd.Decompress(compressor.Compress(Text)));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressionOptions { Strategy = (ZstdStrategy)10 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZstdCompressionOptions { Strategy = (ZstdStrategy)(-1) });
    }

    [Fact]
    public void AFrameSaysItsContentSizeOnlyWhenAsked()
    {
        using var silent = new ZstdCompressor(new ZstdCompressionOptions { WriteContentSize = false });
        var frame = silent.Compress(Text);
        Assert.Equal(-1, Zstd.GetFrameContentLength(frame));
        Assert.Equal(Text, Zstd.Decompress(frame));
        Assert.Equal(Text.Length, Zstd.GetFrameContentLength(Zstd.Compress(Text)));
    }

    [Fact]
    public void AFrameSaysItsDictionaryOnlyWhenAsked()
    {
        using var dictionary = ZstdDictionary.Train(Samples, 4096);
        using var named = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        using var unnamed = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary, WriteDictionaryId = false });
        using var decompressor = new ZstdDecompressor(dictionary);

        Assert.NotEqual(0, dictionary.Id);
        Assert.Equal(dictionary.Id, Zstd.GetFrameDictionaryId(named.Compress(Samples[1])));
        var frame = unnamed.Compress(Samples[1]);
        Assert.Equal(0, Zstd.GetFrameDictionaryId(frame));
        Assert.Equal(Samples[1], decompressor.Decompress(frame));
    }

    // A shared digested dictionary ignores these numbers for small inputs; the options have to win all the same.
    [Fact]
    public void TheMatchSearchNumbersHoldWithADictionaryToo()
    {
        using var dictionary = ZstdDictionary.Train(Samples, 8192, level: 19);
        var options = new ZstdCompressionOptions { Dictionary = dictionary, Level = 1, Strategy = ZstdStrategy.Fast, HashLog = 6, MinMatchLength = 7 };
        using var shared = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary });
        using var own = new ZstdCompressor(options);
        using var decompressor = new ZstdDecompressor(dictionary);

        var data = Record(1001);
        var weaker = own.Compress(data);
        Assert.True(weaker.Length > shared.Compress(data).Length);
        Assert.Equal(data, decompressor.Decompress(weaker));
        Assert.Equal(dictionary.Id, Zstd.GetFrameDictionaryId(weaker));
        Assert.Equal(19, Reached(options, ZSTD_cParameter.ZSTD_c_compressionLevel));
        Assert.Equal(6, Reached(options, ZSTD_cParameter.ZSTD_c_hashLog));

        // The compressor's own copy does the work of the shared one: with a number that costs little, the frame is as short.
        using var copying = new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary, SearchLog = 4 });
        using var without = new ZstdCompressor(new ZstdCompressionOptions { SearchLog = 4 });
        Assert.True(copying.Compress(data).Length < without.Compress(data).Length * 2 / 3);

        // The compressor keeps its copy.
        dictionary.Dispose();
        Assert.Equal(weaker, own.Compress(data));
        Assert.Throws<ObjectDisposedException>(() => new ZstdCompressor(options));
    }

    [Fact]
    public void ACorruptedDictionaryIsSaidWhenTheCompressorIsMade()
    {
        byte[] broken = [0x37, 0xA4, 0x30, 0xEC, 1, 0, 0, 0, .. Enumerable.Repeat((byte)0xFF, 100)];
        using var dictionary = new ZstdDictionary(broken);

        Assert.Throws<ZstdException>(() => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary }));
        Assert.Throws<ZstdException>(() => new ZstdCompressor(new ZstdCompressionOptions { Dictionary = dictionary, HashLog = 10 }));
        Assert.Throws<ZstdException>(() => new ZstdStream(new MemoryStream(), new ZstdCompressionOptions { Dictionary = dictionary, SearchLog = 2 }));
    }
}

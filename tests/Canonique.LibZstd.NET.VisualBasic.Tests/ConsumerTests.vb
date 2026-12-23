' SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
' SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
' SPDX-License-Identifier: BSD-3-Clause

Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Text
Imports Canonique.LibZstd
Imports Xunit

' Visual Basic is a Tier 2 language of the safe package: it is used here as a consumer would.
Public Class ConsumerTests
    Private Shared ReadOnly Text As Byte() = Encoding.UTF8.GetBytes(String.Concat(Enumerable.Repeat("Visual Basic and zstd. ", 500)))

    <Fact>
    Public Sub OneShotGoesThereAndBack()
        Dim frame = Zstd.Compress(Text, 9)
        Assert.True(frame.Length < Text.Length \ 10)
        Assert.Equal(Text, Zstd.Decompress(frame))
    End Sub

    <Fact>
    Public Sub ACompressorWithOptionsWorks()
        Using compressor As New ZstdCompressor(New ZstdCompressionOptions With {.Level = 5, .Checksum = True}),
              decompressor As New ZstdDecompressor()
            Assert.Equal(Text, decompressor.Decompress(compressor.Compress(Text)))
        End Using
    End Sub

    <Fact>
    Public Sub AStreamWorks()
        Dim buffer As New MemoryStream()
        Using stream As New ZstdStream(buffer, CompressionMode.Compress, leaveOpen:=True)
            stream.Write(Text, 0, Text.Length)
        End Using
        buffer.Position = 0
        Dim back As New MemoryStream()
        Using stream As New ZstdStream(buffer, CompressionMode.Decompress)
            stream.CopyTo(back)
        End Using
        Assert.Equal(Text, back.ToArray())
    End Sub

    <Fact>
    Public Sub AnErrorIsAnException()
        Dim thrown = Assert.Throws(Of ZstdException)(Function() Zstd.Decompress(Encoding.UTF8.GetBytes("not zstd")))
        Assert.Equal(ZstdErrorCode.PrefixUnknown, thrown.ErrorCode)
    End Sub

    ' The rule for Visual Basic: beside everything that takes a span, the same with arrays.
    <Fact>
    Public Sub EveryOperationTakesArrays()
        Dim frame(Zstd.GetMaxCompressedLength(Text.Length) - 1) As Byte
        Dim back(Text.Length - 1) As Byte
        Dim written = Zstd.Compress(Text, frame, 5)
        ReDim Preserve frame(written - 1)
        Assert.Equal(CLng(Text.Length), Zstd.GetFrameContentLength(frame))
        Assert.Equal(Text.Length, Zstd.Decompress(frame, back))
        Assert.Equal(Text, back)
        Assert.Equal(Text, Zstd.Decompress(frame, Text.Length))
        Assert.Throws(Of ZstdException)(Function() Zstd.Decompress(frame, 10))

        Using compressor As New ZstdCompressor(), decompressor As New ZstdDecompressor()
            Dim room(Zstd.GetMaxCompressedLength(Text.Length) - 1) As Byte
            Dim length = compressor.Compress(Text, room)
            Assert.True(compressor.TryCompress(Text, room, length))
            Dim little(7) As Byte
            Assert.False(compressor.TryCompress(Text, little, length))
            Assert.Equal(Text, decompressor.Decompress(compressor.Compress(Text), Text.Length))
            Assert.Equal(Text.Length, decompressor.Decompress(compressor.Compress(Text), back))
        End Using
    End Sub

    <Fact>
    Public Sub OptionsAndADictionaryWork()
        Using dictionary As New ZstdDictionary(Text),
              compressor As New ZstdCompressor(New ZstdCompressionOptions With {.Dictionary = dictionary}),
              decompressor As New ZstdDecompressor(dictionary)
            Dim frame = compressor.Compress(Text)
            Assert.Equal(Text, decompressor.Decompress(frame))
            Using stream As New ZstdStream(New MemoryStream(frame), New ZstdDecompressionOptions With {.Dictionary = dictionary, .MaxWindowLog = 27}),
                  back As New MemoryStream()
                stream.CopyTo(back)
                Assert.Equal(Text, back.ToArray())
            End Using
        End Using
    End Sub
    <Fact>
    Public Sub MatchSearchOptionsPrefixesAndAKnownLengthWork()
        Dim options As New ZstdCompressionOptions With {.Strategy = ZstdStrategy.Lazy2, .SearchLog = 4, .WriteDictionaryId = False}
        Using compressor As New ZstdCompressor(options), decompressor As New ZstdDecompressor()
            Dim newer = Text.Concat(Encoding.UTF8.GetBytes("and more")).ToArray()
            Dim frame = compressor.CompressWithPrefix(newer, Text)
            Assert.True(frame.Length < 100)
            Assert.Equal(newer, decompressor.DecompressWithPrefix(frame, Text))
            Assert.Equal(newer, decompressor.DecompressWithPrefix(frame, Text, newer.Length))

            Dim room(Zstd.GetMaxCompressedLength(newer.Length) - 1) As Byte
            Dim length = compressor.CompressWithPrefix(newer, Text, room)
            ReDim Preserve room(length - 1)
            Dim back(newer.Length - 1) As Byte
            Assert.Equal(newer.Length, decompressor.DecompressWithPrefix(room, Text, back))
            Assert.Equal(newer, back)
            Assert.Equal(length, Zstd.GetFrameCompressedLength(room))
            Assert.Equal(0L, Zstd.GetFrameDictionaryId(room))
            Assert.True(Zstd.GetFrameWindowSize(room) > 0)
            Assert.True(compressor.GetMemoryUsage() > 0)
            Assert.True(decompressor.GetMemoryUsage() > 0)
        End Using

        Dim buffer As New MemoryStream()
        Using stream As New ZstdStream(buffer, New ZstdCompressionOptions(), Text.Length, leaveOpen:=True)
            stream.Write(Text, 0, Text.Length)
        End Using
        Assert.Equal(CLng(Text.Length), Zstd.GetFrameContentLength(buffer.ToArray()))
    End Sub

    <Fact>
    Public Sub ADictionaryOfContentWorks()
        Dim samples = Enumerable.Range(0, 200).Select(Function(i) Encoding.UTF8.GetBytes($"{{""id"":{i},""name"":""item {i}"",""ok"":true}}")).ToArray()
        Using dictionary = ZstdDictionary.FromContent(Text, samples, id:=4242),
              compressor As New ZstdCompressor(New ZstdCompressionOptions With {.Dictionary = dictionary})
            Assert.Equal(4242L, dictionary.Id)
            Assert.True(dictionary.HeaderLength > 0)
            Assert.Equal(4242L, Zstd.GetFrameDictionaryId(compressor.Compress(Text)))
            Assert.True(dictionary.GetMemoryUsage() > 0)
        End Using
    End Sub
End Class

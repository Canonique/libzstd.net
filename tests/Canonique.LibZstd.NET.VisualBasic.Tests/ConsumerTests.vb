' SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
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
End Class

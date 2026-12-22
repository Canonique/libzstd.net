// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

// F# is a Tier 2 language of the safe package: it is used here as a consumer would.
module Canonique.LibZstd.FSharp.Tests.ConsumerTests

open System
open System.IO
open System.IO.Compression
open System.Text
open Canonique.LibZstd
open Xunit

let private text = Encoding.UTF8.GetBytes(String.replicate 500 "F# and zstd. ")

[<Fact>]
let ``one shot goes there and back`` () =
    let frame = Zstd.Compress(text, 9)
    Assert.True(frame.Length < text.Length / 10)
    Assert.Equal<byte[]>(text, Zstd.Decompress(frame))

[<Fact>]
let ``a compressor with options works`` () =
    use compressor = new ZstdCompressor(ZstdCompressionOptions(Level = 5, Checksum = true))
    use decompressor = new ZstdDecompressor()
    Assert.Equal<byte[]>(text, decompressor.Decompress(compressor.Compress(text)))

[<Fact>]
let ``a stream works`` () =
    let buffer = new MemoryStream()
    do
        use stream = new ZstdStream(buffer, CompressionMode.Compress, leaveOpen = true)
        stream.Write(text, 0, text.Length)
    buffer.Position <- 0L
    let back = new MemoryStream()
    do
        use stream = new ZstdStream(buffer, CompressionMode.Decompress)
        stream.CopyTo(back)
    Assert.Equal<byte[]>(text, back.ToArray())

[<Fact>]
let ``an error is an exception`` () =
    let thrown = Assert.Throws<ZstdException>(fun () -> Zstd.Decompress(Encoding.UTF8.GetBytes "not zstd") |> ignore)
    Assert.Equal(ZstdErrorCode.PrefixUnknown, thrown.ErrorCode)

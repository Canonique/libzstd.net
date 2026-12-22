<!-- SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com> -->
<!-- SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co> -->
<!-- SPDX-License-Identifier: BSD-3-Clause -->

# LibZstd.NET

[Zstandard](https://github.com/facebook/zstd) for .NET 10 and later, in two packages:

| Package | What it is |
| --- | --- |
| `Canonique.LibZstd.NET` | The API to use: streams, compressors and decompressors, dictionaries, errors as exceptions. No pointers, no `unsafe`. |
| `Canonique.InvokeLibZstd.NET` | `zstd.h`, `zdict.h` and `zstd_errors.h` one to one, as P/Invoke declarations, with libzstd itself for every platform. For what the first package does not cover. |

LibZstd.NET is under the BSD-3-Clause license
([LICENSE.txt](https://github.com/Canonique/libzstd.net/blob/main/LICENSE.txt)). The libzstd it carries is used and
redistributed under its BSD-3-Clause license as well (`THIRD-PARTY-NOTICES.md`). Its own code, and not
libzstd, is also covered by the [patent grants](https://github.com/Canonique/libzstd.net/blob/main/PATENTS.md) of
Progmasoft and Canonique, each for its own part.

## Moving from the Progmasoft packages

`Canonique.LibZstd.NET` and `Canonique.InvokeLibZstd.NET` continue `Progmasoft.LibZstd.NET` and
`Progmasoft.InvokeLibZstd.NET`. To move, change the package ID and the namespace (`Progmasoft.LibZstd` to
`Canonique.LibZstd`, `Progmasoft.InvokeLibZstd` to `Canonique.InvokeLibZstd`) and
build again: what was compiled against the old packages does not find the new types. The old packages get critical security
updates only.

In the Invoke package nothing else changes. The other package's API changed in these places since the previews of
`Progmasoft.LibZstd.NET`:

| Before | Now |
| --- | --- |
| `Zstd.GetDecompressedLength(data)` | `Zstd.GetFrameContentLength(data)` |
| `new ZstdDecompressor(dictionary, maxWindowLog)` | `new ZstdDecompressor(new ZstdDecompressionOptions { ... })` |
| `new ZstdStream(stream, dictionary, maxWindowLog, leaveOpen)` | `new ZstdStream(stream, new ZstdDecompressionOptions { ... }, leaveOpen)` |

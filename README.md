<!-- SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com> -->
<!-- SPDX-License-Identifier: BSD-3-Clause -->

# LibZstd.NET

[Zstandard](https://github.com/facebook/zstd) for .NET 10 and later, in two packages:

| Package | What it is |
| --- | --- |
| `Progmasoft.LibZstd.NET` | The API to use: streams, compressors and decompressors, dictionaries, errors as exceptions. No pointers, no `unsafe`. |
| `Progmasoft.InvokeLibZstd.NET` | `zstd.h`, `zdict.h` and `zstd_errors.h` one to one, as P/Invoke declarations, with libzstd itself for every platform. For what the first package does not cover. |

LibZstd.NET is under the BSD-3-Clause license ([LICENSE.txt](LICENSE.txt)). The libzstd it carries is used and
redistributed under its BSD-3-Clause license as well (`THIRD-PARTY-NOTICES.md`). Progmasoft's own code is also
covered by the [Progmasoft Patent Grant 1.1](PATENTS.md).

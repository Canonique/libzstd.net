<!-- SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com> -->
<!-- SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co> -->
<!-- SPDX-License-Identifier: BSD-3-Clause -->

# LibZstd.NET

[Zstandard](https://github.com/facebook/zstd) for .NET 10 and later, in three packages:

| Package | What it is |
| --- | --- |
| `Canonique.LibZstd.NET` | The API to use: streams, compressors and decompressors, dictionaries, errors as exceptions. No pointers, no `unsafe`. |
| `Canonique.InvokeLibZstd.NET` | All of `zstd.h`, `zdict.h` and `zstd_errors.h` one to one, as P/Invoke declarations, with libzstd itself for every platform. For what the first package does not cover. |
| `Canonique.LibZstd.NET.Sdk` | A project SDK: `Microsoft.NET.Sdk` with `Canonique.LibZstd.NET` already in it. |

## What is reachable where

`Canonique.LibZstd.NET` covers libzstd's stable functionality: compression and decompression in one call or as a stream,
every stable parameter, a known content length, reference prefixes, dictionaries (loading, training, and making one of
your own content), what a frame header says, and memory use. The stable functions it does not call are deprecated or
another way to do the same, such as the older streaming functions.

`Canonique.InvokeLibZstd.NET`, which the first package depends on, declares every function of the three headers under
libzstd's own names, the experimental ones (`ZSTD_STATIC_LINKING_ONLY`, `ZDICT_STATIC_LINKING_ONLY`) included. libzstd
may change those in any version, so they are marked with the diagnostic `CLZ0001`, and C# does not compile a use of them
until you opt in, in the project:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);CLZ0001</NoWarn>
</PropertyGroup>
```

or in the code, with `#pragma warning disable CLZ0001`. Visual Basic only warns with `CLZ0001`, and F# warns with its own
`FS0057`. For a member that the header deprecates, C# shows the `[Obsolete]` warning instead of `CLZ0001`.

## The project SDK

```xml
<Project Sdk="Canonique.LibZstd.NET.Sdk/1.6.0.3">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

This is a `Microsoft.NET.Sdk` project with two additions:

- It references the newest stable `Canonique.LibZstd.NET`, as NuGet finds it at restore, and never a preview.
- `Canonique.LibZstd` is among the implicit usings when `ImplicitUsings` is on, and among Visual Basic's implicit
  imports. F# has neither, so there you write `open Canonique.LibZstd`.

The version after the SDK's name is the SDK's own and does not choose the library's. To stay on one version of the
library, set it:

```xml
<CanoniqueLibZstdVersion>1.6.0.3</CanoniqueLibZstdVersion>
```

A [lock file](https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files#locking-dependencies)
keeps the version found until you update it. Set the property as well if your NuGet sources have a minimum package age
(`minPublishAgeHours`), which does not work with a floating version. With central package management, the property is
the place for the version too: a `PackageVersion` for `Canonique.LibZstd.NET` is an error (NU1009).

## License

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

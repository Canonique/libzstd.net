#!/bin/sh
# SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
# SPDX-License-Identifier: BSD-3-Clause
#
# Uses the packed Canonique.LibZstd.NET.Sdk as a project of someone else's would: run.sh <directory of the three .nupkg>.
# Everything, NuGet's package folder included, is in a temporary directory, so no cached package can answer for ours.
set -eu

packages=$(cd "$1" && pwd)
sdk=$(ls "$packages"/Canonique.LibZstd.NET.Sdk.*.nupkg)
[ "$(printf '%s\n' "$sdk" | wc -l)" -eq 1 ] || { echo "not one SDK package in $packages" >&2; exit 1; }
version=${sdk##*/Canonique.LibZstd.NET.Sdk.}
version=${version%.nupkg}

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
export NUGET_PACKAGES="$work/packages" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_UI_LANGUAGE=en
export MSBUILDDISABLENODEREUSE=1
failed=0

fail() {
  echo "FAILED: $1" >&2
  [ -f "$work/log" ] && tail -n 20 "$work/log" >&2
  failed=1
}

# config <directory> <feed>: only our packages come from the feed, and they come from nowhere else.
config() {
  mkdir -p "$1"
  cat > "$1/NuGet.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="ours" value="$2" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="ours"><package pattern="Canonique.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
}

# project <name> <extension> <properties>: a console project on the SDK.
project() {
  mkdir -p "$work/real/$1"
  cat > "$work/real/$1/$1.$2" <<XML
<Project Sdk="Canonique.LibZstd.NET.Sdk/$version">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    $3
  </PropertyGroup>
</Project>
XML
}

# runs <name>: the project builds, and its program compresses and decompresses.
runs() {
  if dotnet run --project "$work/real/$1" > "$work/log" 2>&1 && grep -q '^round trip$' "$work/log"; then
    echo "passed: $1"
  else
    fail "$1"
  fi
}

# --- The packages just built, at their own version, which is a prerelease in every build but a release. ---
config "$work/real" "$packages"
pin="<CanoniqueLibZstdVersion>$version</CanoniqueLibZstdVersion>"
csharp='byte[] data = [1, 2, 3];
System.Console.WriteLine(System.MemoryExtensions.SequenceEqual<byte>(Zstd.Decompress(Zstd.Compress(data)), data) ? "round trip" : "differs");'

project csharp csproj "<ImplicitUsings>enable</ImplicitUsings>$pin"
printf '%s\n' "$csharp" > "$work/real/csharp/Program.cs"
runs csharp

# Without ImplicitUsings the package is there and the namespace is not, as in Microsoft's own SDKs.
project explicit csproj "$pin"
printf 'using Canonique.LibZstd;\n%s\n' "$csharp" > "$work/real/explicit/Program.cs"
runs explicit
project off csproj "$pin"
printf '%s\n' "$csharp" > "$work/real/off/Program.cs"
if dotnet build "$work/real/off" > "$work/log" 2>&1; then
  fail "off: the namespace is imported without ImplicitUsings"
elif grep -q "CS0103.*'Zstd'" "$work/log"; then
  echo "passed: off"
else
  fail "off: another error than the missing namespace"
fi

project visualbasic vbproj "$pin"
cat > "$work/real/visualbasic/Program.vb" <<'VB'
Module Program
    Sub Main()
        Dim data As Byte() = {1, 2, 3}
        Console.WriteLine(If(Zstd.Decompress(Zstd.Compress(data)).SequenceEqual(data), "round trip", "differs"))
    End Sub
End Module
VB
runs visualbasic

project fsharp fsproj "$pin"
sed -i.bak 's#</Project>#<ItemGroup><Compile Include="Program.fs" /></ItemGroup></Project>#' "$work/real/fsharp/fsharp.fsproj"
cat > "$work/real/fsharp/Program.fs" <<'FS'
open Canonique.LibZstd
let data = [| 1uy; 2uy; 3uy |]
printfn "%s" (if Zstd.Decompress(Zstd.Compress(data)) = data then "round trip" else "differs")
FS
runs fsharp

# --- Which version "*" takes: stand-ins of three versions, the newest of them a preview. ---
feed="$work/feed"
mkdir -p "$feed" "$work/stub"
cp "$sdk" "$feed/"
cat > "$work/stub/stub.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <PackageId>Canonique.LibZstd.NET</PackageId>
  </PropertyGroup>
</Project>
XML
for stub in 1.6.0.3 1.6.0.12 1.7.0.1-preview.1.final; do
  dotnet pack "$work/stub" -p:PackageVersion="$stub" -o "$feed" > "$work/log" 2>&1 || fail "packing the stand-in $stub"
done

# resolves <name> <version> <properties>: restore takes that version of Canonique.LibZstd.NET.
resolves() {
  mkdir -p "$work/newest/$1"
  cat > "$work/newest/$1/$1.csproj" <<XML
<Project Sdk="Canonique.LibZstd.NET.Sdk/$version">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework>$3</PropertyGroup>
</Project>
XML
  if dotnet restore "$work/newest/$1" > "$work/log" 2>&1 \
    && grep -q "\"Canonique.LibZstd.NET/$2\"" "$work/newest/$1/obj/project.assets.json"; then
    echo "passed: $1"
  else
    fail "$1"
  fi
}

config "$work/newest" "$feed"
resolves newest 1.6.0.12 ""
resolves pinned 1.6.0.3 "<CanoniqueLibZstdVersion>1.6.0.3</CanoniqueLibZstdVersion>"
# Central package management is on only with this file; a floating version is an error there unless an SDK defines it.
mkdir -p "$work/newest/central"
cat > "$work/newest/central/Directory.Packages.props" <<'XML'
<Project>
  <PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>
</Project>
XML
resolves central 1.6.0.12 ""

exit "$failed"

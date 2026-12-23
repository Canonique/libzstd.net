// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Canonique.InvokeLibZstd;
using Xunit;

namespace Canonique.InvokeLibZstd.Tests;

// The declarations against the headers, which are the authority: a wrong width or a missing parameter corrupts memory.
public sealed class HeaderTests
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private const string Namespace = "Canonique.InvokeLibZstd.";

    // Not values: export and deprecation macros, include guards, the text helpers of the version and C's type aliases.
    private static readonly string[] NotValues =
    [
        "ZDICT_DEPRECATED", "ZDICT_GCC_VERSION", "ZDICTLIB_API", "ZDICTLIB_HIDDEN", "ZDICTLIB_STATIC_API", "ZDICTLIB_VISIBLE",
        "ZSTD_DEPRECATED", "ZSTD_ERRORS_H_398273423", "ZSTD_EXPAND_AND_QUOTE", "ZSTD_frameHeader", "ZSTD_frameType_e",
        "ZSTD_H_235446", "ZSTD_H_ZSTD_STATIC_LINKING_ONLY", "ZSTD_LIB_VERSION", "ZSTD_paramSwitch_e", "ZSTD_QUOTE",
        "ZSTD_sequenceFormat_e", "ZSTD_ZDICT_H", "ZSTD_ZDICT_H_STATIC", "ZSTDERRORLIB_API", "ZSTDERRORLIB_HIDDEN",
        "ZSTDERRORLIB_VISIBLE", "ZSTDLIB_API", "ZSTDLIB_HIDDEN", "ZSTDLIB_STATIC_API", "ZSTDLIB_VISIBLE",
    ];

    private static CHeaders Headers => CHeaders.Instance;

    [Fact]
    public void EveryFunctionOfTheHeadersIsDeclaredAndNothingElseIs()
    {
        Assert.Equal(78, Headers.Functions.Count(function => !function.Experimental));
        Assert.Equal(108, Headers.Functions.Count(function => function.Experimental));
        Assert.Equal(
            Headers.Functions.Select(function => function.Name).Order(StringComparer.Ordinal),
            Imports().Select(method => method.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheExperimentalAndTheDeprecatedFunctionsAreMarked()
    {
        var imports = Imports().ToDictionary(method => method.Name, StringComparer.Ordinal);
        Assert.Equal(26, Headers.Functions.Count(function => function.Deprecation is not null));
        Assert.All(Headers.Functions, function =>
        {
            var method = imports[function.Name];
            Assert.Equal((function.Name, function.Experimental ? "CLZ0001" : null), (function.Name, DiagnosticId(method)));
            var obsolete = method.GetCustomAttribute<ObsoleteAttribute>();

            // ZSTD_getDecompressedSize had its message before; the header's is the same.
            Assert.Equal((function.Name, function.Deprecation), (function.Name, obsolete?.Message));
        });
    }

    [Fact]
    public void EverySignatureIsTheHeaders()
    {
        var imports = Imports().ToDictionary(method => method.Name, StringComparer.Ordinal);
        Assert.All(Headers.Functions, function =>
        {
            var method = imports[function.Name];
            var import = method.GetCustomAttribute<DllImportAttribute>()!;
            Assert.Equal(LibZstd.Library, import.Value);
            Assert.Equal(CallingConvention.Cdecl, import.CallingConvention);
            Assert.True(import.ExactSpelling);
            Assert.Equal(function.Name, import.EntryPoint);

            var parameters = method.GetParameters();
            Assert.Equal((function.Name, function.Parameters.Count), (function.Name, parameters.Length));
            AssertType($"{function.Name} returns", function.Return, method.ReturnType, method.ReturnParameter.GetModifiedParameterType());
            foreach (var (expected, actual) in function.Parameters.Zip(parameters))
            {
                // Two parameters of one type in the wrong order would pass the types alone.
                Assert.Equal((function.Name, expected.Name), (function.Name, actual.Name));
                AssertType($"{function.Name}({expected.Name})", expected.Type, actual.ParameterType, actual.GetModifiedParameterType());
            }
        });
    }

    [Fact]
    public void EveryFunctionIsAnExportOfTheNativeLibrary()
    {
        var library = NativeLibrary.Load(LibZstd.Library, typeof(LibZstd).Assembly, searchPath: null);
        try
        {
            var missing = Imports().Select(method => method.Name).Where(name => !NativeLibrary.TryGetExport(library, name, out _));
            Assert.Empty(missing);
        }
        finally
        {
            NativeLibrary.Free(library);
        }
    }

    [Fact]
    public void EveryTypeOfTheHeadersIsDeclaredAndNothingElseIs()
    {
        var expected = Headers.Enums.Select(type => (type.Name, type.Experimental, Enum: true))
            .Concat(Headers.Structs.Select(type => (type.Name, type.Experimental, Enum: false)))
            .Concat(Headers.Opaque.Select(pair => (Name: pair.Key, Experimental: pair.Value, Enum: false)))
            .ToDictionary(type => Namespace + type.Name, StringComparer.Ordinal);
        var declared = typeof(LibZstd).Assembly.GetExportedTypes().Where(type => type != typeof(LibZstd)).ToArray();

        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), declared.Select(type => type.FullName!).Order(StringComparer.Ordinal));
        Assert.All(declared, type =>
        {
            var header = expected[type.FullName!];
            Assert.Equal((type.Name, header.Enum), (type.Name, type.IsEnum));
            Assert.Equal((type.Name, header.Experimental ? "CLZ0001" : null), (type.Name, DiagnosticId(type)));
        });
    }

    [Fact]
    public void EveryStructHasTheHeadersFields()
    {
        Assert.All(Headers.Structs, header =>
        {
            var type = Declared(header.Name);
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(field => field.MetadataToken).ToArray();
            Assert.Equal(header.Fields.Select(field => field.Name), fields.Select(field => field.Name), StringComparer.Ordinal);
            Assert.True(type.IsLayoutSequential);
            foreach (var (expected, actual) in header.Fields.Zip(fields))
            {
                AssertType($"{header.Name}.{expected.Name}", expected.Type, actual.FieldType, actual.GetModifiedFieldType());
            }
        });
        Assert.All(Headers.Opaque.Keys, name => Assert.Empty(Declared(name).GetFields(BindingFlags.Public | BindingFlags.Instance)));
    }

    // The sizes and offsets a C program built with clang against native/include prints on a 64-bit machine.
    [Theory]
    [InlineData(typeof(ZSTD_FrameHeader), 48, "frameContentSize 0 windowSize 8 blockSizeMax 16 frameType 20 headerSize 24 dictID 28 checksumFlag 32 _reserved1 36 _reserved2 40")]
    [InlineData(typeof(ZSTD_bounds), 16, "error 0 lowerBound 8 upperBound 12")]
    [InlineData(typeof(ZSTD_inBuffer), 24, "src 0 size 8 pos 16")]
    [InlineData(typeof(ZSTD_outBuffer), 24, "dst 0 size 8 pos 16")]
    [InlineData(typeof(ZDICT_params_t), 12, "compressionLevel 0 notificationLevel 4 dictID 8")]
    [InlineData(typeof(ZSTD_Sequence), 16, "offset 0 litLength 4 matchLength 8 rep 12")]
    [InlineData(typeof(ZSTD_compressionParameters), 28, "windowLog 0 chainLog 4 hashLog 8 searchLog 12 minMatch 16 targetLength 20 strategy 24")]
    [InlineData(typeof(ZSTD_frameParameters), 12, "contentSizeFlag 0 checksumFlag 4 noDictIDFlag 8")]
    [InlineData(typeof(ZSTD_parameters), 40, "cParams 0 fParams 28")]
    [InlineData(typeof(ZSTD_customMem), 24, "customAlloc 0 customFree 8 opaque 16")]
    [InlineData(typeof(ZSTD_frameProgression), 40, "ingested 0 consumed 8 produced 16 flushed 24 currentJobID 32 nbActiveWorkers 36")]
    [InlineData(typeof(ZDICT_cover_params_t), 48, "k 0 d 4 steps 8 nbThreads 12 splitPoint 16 shrinkDict 24 shrinkDictMaxRegression 28 zParams 32")]
    [InlineData(typeof(ZDICT_fastCover_params_t), 56, "k 0 d 4 f 8 steps 12 nbThreads 16 splitPoint 24 accel 32 shrinkDict 36 shrinkDictMaxRegression 40 zParams 44")]
    [InlineData(typeof(ZDICT_legacy_params_t), 16, "selectivityLevel 0 zParams 4")]
    public void EveryStructIsLaidOutAsInC(Type type, int size, string offsets)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(offsets);

        // The numbers are those of a 64-bit process, the only kind the packages carry a libzstd for.
        Assert.Equal(8, IntPtr.Size);

        Assert.Equal(size, Marshal.SizeOf(RuntimeHelpers.GetUninitializedObject(type)));
        var words = offsets.Split(' ');
        Assert.Equal(type.GetFields().Length, words.Length / 2);
        for (var i = 0; i < words.Length; i += 2)
        {
            Assert.Equal((words[i], words[i + 1]), (words[i], Marshal.OffsetOf(type, words[i]).ToString(CultureInfo.InvariantCulture)));
        }
    }

    [Fact]
    public void EveryStructHasItsLayoutChecked()
    {
        var checkedTypes = typeof(HeaderTests).GetMethod(nameof(EveryStructIsLaidOutAsInC))!
            .GetCustomAttributesData()
            .Where(data => data.AttributeType == typeof(InlineDataAttribute))
            .SelectMany(data => (IReadOnlyCollection<CustomAttributeTypedArgument>)data.ConstructorArguments[0].Value!)
            .Select(argument => argument.Value)
            .OfType<Type>()
            .Select(type => type.Name);
        Assert.Equal(Headers.Structs.Select(type => type.Name).Order(StringComparer.Ordinal), checkedTypes.Order(StringComparer.Ordinal));
    }

    // Each enum has the header's members and the names libzstd's macros give them, with the header's values.
    [Fact]
    public void EveryEnumHasTheHeadersMembers()
    {
        Assert.All(Headers.Enums, header =>
        {
            var type = Declared(header.Name);
            var expected = header.Members.ToDictionary(StringComparer.Ordinal);
            foreach (var macro in Headers.Macros.Values)
            {
                if (IsParameterAlias(macro) && header.Members.TryGetValue(macro.Body, out var value))
                {
                    expected.Add(macro.Name, value);
                }
            }

            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Static);
            Assert.Equal(
                expected.Select(pair => $"{pair.Key} = {pair.Value}").Order(StringComparer.Ordinal),
                fields.Select(field => $"{field.Name} = {(int)field.GetRawConstantValue()!}").Order(StringComparer.Ordinal));
            Assert.Equal(typeof(int), type.GetEnumUnderlyingType());

            // In a stable enum, the experimental members are the experimentalParams and their names.
            var experimental = header.Members.Where(pair => pair.Key.Contains("_experimentalParam", StringComparison.Ordinal)).Select(pair => pair.Value).ToHashSet();
            Assert.All(fields, field => Assert.Equal(
                (field.Name, experimental.Contains(expected[field.Name]) ? "CLZ0001" : null),
                (field.Name, DiagnosticId(field))));
        });
    }

    [Fact]
    public void EveryConstantOfTheHeadersIsDeclaredWithItsValue()
    {
        var values = Headers.Macros.Values
            .Where(macro => macro.Parameters is null && !NotValues.Contains(macro.Name) && !IsParameterAlias(macro))
            .ToArray();

        Assert.All(values, macro =>
        {
            var member = Assert.Single(typeof(LibZstd).GetMember(macro.Name, Members));
            Assert.Equal((macro.Name, macro.Experimental ? "CLZ0001" : null), (macro.Name, DiagnosticId(member)));
            var value = member switch
            {
                FieldInfo field => field.IsLiteral ? field.GetRawConstantValue() : null,
                PropertyInfo property => property.GetValue(null),
                _ => null,
            };
            Assert.NotNull(value);
            if (value is string text)
            {
                Assert.Equal("1.6.0", text);
                return;
            }

            // C's arithmetic on unsigned values wraps.
            var expected = Headers.Evaluate(macro.Body) & ulong.MaxValue;
            Assert.Equal((macro.Name, expected), (macro.Name, Number(value)));
        });

        // ZSTD_defaultCMem is a constant of C, not a macro.
        var declared = typeof(LibZstd).GetFields(Members).Select(field => field.Name)
            .Concat(typeof(LibZstd).GetProperties(Members).Select(property => property.Name))
            .Except([nameof(LibZstd.Library), "ZSTD_defaultCMem"], StringComparer.Ordinal);
        Assert.Equal(values.Select(macro => macro.Name).Order(StringComparer.Ordinal), declared.Order(StringComparer.Ordinal));
    }

    [Fact]
    public unsafe void TheDefaultAllocatorIsNone()
    {
        var none = LibZstd.ZSTD_defaultCMem;
        Assert.True(none.customAlloc == null);
        Assert.True(none.customFree == null);
        Assert.True(none.opaque == null);
    }

    [Fact]
    public void EveryFunctionLikeMacroIsAMethodThatComputesTheSame()
    {
        var macros = Headers.Macros.Values.Where(macro => macro.Parameters is not null && !NotValues.Contains(macro.Name)).ToArray();
        var methods = typeof(LibZstd).GetMethods(Members)
            .Where(method => !method.IsSpecialName && method.GetCustomAttribute<DllImportAttribute>() is null)
            .ToDictionary(method => method.Name, StringComparer.Ordinal);
        Assert.Equal(macros.Select(macro => macro.Name).Order(StringComparer.Ordinal), methods.Keys.Order(StringComparer.Ordinal));

        var largest = IntPtr.Size == 8 ? 0xFF00FF00FF00FF00UL : 0xFF00FF00UL;
        ulong[] sizes = [0, 1, 1023, 1024, 1025, 4096, (128 << 10) - 1, 128 << 10, (128 << 10) + 1, 1 << 30, largest - 1, largest, largest + 1];
        ulong[] blockSizes = [1 << 10, 1 << 17];

        Assert.All(macros, macro =>
        {
            var method = methods[macro.Name];
            Assert.Equal((macro.Name, macro.Experimental ? "CLZ0001" : null), (macro.Name, DiagnosticId(method)));
            var cases = macro.Parameters! switch
            {
                ["format"] => [[0], [1]],
                ["srcSize"] => sizes.Select(size => new[] { size }),
                ["originalSize", "blockSize"] => sizes.Where(size => size <= 1 << 30).SelectMany(size => blockSizes.Select(block => new[] { size, block })),
                _ => throw new InvalidOperationException($"no cases for {macro.Name}"),
            };
            foreach (var arguments in cases)
            {
                var bound = macro.Parameters!.Zip(arguments).ToDictionary(pair => pair.First, pair => (BigInteger)pair.Second, StringComparer.Ordinal);
                var expected = Headers.Evaluate(macro.Body, bound) & ulong.MaxValue;
                var actual = method.Invoke(null, [.. method.GetParameters().Zip(arguments).Select(pair => Argument(pair.First.ParameterType, pair.Second))]);
                Assert.Equal((macro.Name, string.Join(',', arguments), expected), (macro.Name, string.Join(',', arguments), Number(actual!)));
            }
        });
    }

    // ZSTD_c_rsyncable and the like, the names zstd.h gives to members of the parameter enums.
    private static bool IsParameterAlias(CHeaders.CMacro macro)
        => macro.Name.StartsWith("ZSTD_c_", StringComparison.Ordinal) || macro.Name.StartsWith("ZSTD_d_", StringComparison.Ordinal);

    private static object Argument(Type type, ulong value)
        => type.IsEnum ? Enum.ToObject(type, value) : type == typeof(nuint) ? checked((nuint)value) : throw new InvalidOperationException($"no argument of {type}");

    private static BigInteger Number(object value) => value switch
    {
        int number => number,
        uint number => number,
        ulong number => number,
        nuint number => (ulong)number,
        Enum number => Convert.ToInt32(number, CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException($"no number in {value.GetType()}"),
    };

    private static IEnumerable<MethodInfo> Imports()
        => typeof(LibZstd).GetMethods(Members).Where(method => method.GetCustomAttribute<DllImportAttribute>() is not null);

    private static Type Declared(string name) => typeof(LibZstd).Assembly.GetType(Namespace + name, throwOnError: true)!;

    private static string? DiagnosticId(MemberInfo member) => member.GetCustomAttribute<ExperimentalAttribute>()?.DiagnosticId;

    // The C# type that stands for a C type: the same width, and pointers to pointers.
    private static void AssertType(string where, string c, Type actual, Type modified)
    {
        var words = c.Replace("*", " * ", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => word is not "const").ToArray();
        var stars = words.Count(word => word is "*");
        var name = string.Join(' ', words.Where(word => word is not "*"));
        if (Headers.Callbacks.TryGetValue(name, out var callback))
        {
            Assert.Equal((where, 0, true), (where, stars, actual.IsFunctionPointer));
            Assert.True(actual.IsUnmanagedFunctionPointer, where);
            Assert.Equal([typeof(CallConvCdecl)], modified.GetFunctionPointerCallingConventions());
            AssertType(where, callback.Return, actual.GetFunctionPointerReturnType(), modified.GetFunctionPointerReturnType());
            var types = actual.GetFunctionPointerParameterTypes();
            Assert.Equal((where, callback.Parameters.Count), (where, types.Length));
            foreach (var (expected, type, modifiedType) in callback.Parameters.Zip(types, modified.GetFunctionPointerParameterTypes()))
            {
                AssertType($"{where} {expected.Name}", expected.Type, type, modifiedType);
            }

            return;
        }

        var managed = name switch
        {
            "void" => "System.Void",
            "char" => "System.SByte",
            "int" => "System.Int32",
            "unsigned" or "unsigned int" => "System.UInt32",
            "unsigned long long" => "System.UInt64",
            "size_t" => "System.UIntPtr",
            "double" => "System.Double",
            _ => Namespace + name,
        };
        Assert.Equal((where, managed + new string('*', stars)), (where, actual.FullName));
    }
}

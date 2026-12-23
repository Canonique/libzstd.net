// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Canonique.InvokeLibZstd.Tests;

/// <summary>
/// What zstd.h, zdict.h and zstd_errors.h declare, read from native/include: the release's headers, which
/// native/Makefile checks. It reads only the C these three headers use, and fails on a declaration it cannot read.
/// </summary>
internal sealed partial class CHeaders
{
    internal sealed record CParameter(string Type, string Name);

    internal sealed record CFunction(string Name, string Return, IReadOnlyList<CParameter> Parameters, bool Experimental, string? Deprecation);

    internal sealed record CMacro(string Name, IReadOnlyList<string>? Parameters, string Body, bool Experimental);

    internal sealed record CEnum(string Name, IReadOnlyDictionary<string, long> Members, bool Experimental);

    internal sealed record CStruct(string Name, IReadOnlyList<CParameter> Fields, bool Experimental);

    private CHeaders()
    {
        Read("zstd_errors.h", null);
        Read("zstd.h", "#if defined(ZSTD_STATIC_LINKING_ONLY) && !defined(ZSTD_H_ZSTD_STATIC_LINKING_ONLY)");
        Read("zdict.h", "#if defined(ZDICT_STATIC_LINKING_ONLY)");
    }

    public static CHeaders Instance { get; } = new();

    public List<CFunction> Functions { get; } = [];

    public Dictionary<string, CMacro> Macros { get; } = new(StringComparer.Ordinal);

    public List<CEnum> Enums { get; } = [];

    public List<CStruct> Structs { get; } = [];

    /// <summary>The names of the opaque types and of the typedefs of one, with whether they are experimental.</summary>
    public Dictionary<string, bool> Opaque { get; } = new(StringComparer.Ordinal);

    /// <summary>The function pointer types.</summary>
    public Dictionary<string, CFunction> Callbacks { get; } = new(StringComparer.Ordinal);

    public static string RepoRoot()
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

    /// <summary>The value of a C constant expression, as C would have it in a <paramref name="sizeOfSizeT"/> byte process.</summary>
    public BigInteger Evaluate(string expression, IReadOnlyDictionary<string, BigInteger>? arguments = null, int? sizeOfSizeT = null)
        => new Expression(this, expression, arguments, sizeOfSizeT ?? IntPtr.Size).Value();

    private void Read(string header, string? experimentalStart)
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "native", "include", header))
            .Replace("\r", "", StringComparison.Ordinal)
            .Replace("\\\n", " ", StringComparison.Ordinal);
        text = Comments().Replace(text, " ");
        var split = text.Length;
        if (experimentalStart is not null)
        {
            split = text.LastIndexOf(experimentalStart, StringComparison.Ordinal);
            if (split < 0)
            {
                throw new InvalidDataException($"{header} has no static-linking-only part");
            }
        }

        ReadPart(text[..split], experimental: false);
        ReadPart(text[split..], experimental: true);
    }

    private void ReadPart(string text, bool experimental)
    {
        foreach (Match match in Define().Matches(text))
        {
            var name = match.Groups["name"].Value;
            var parameters = match.Groups["open"].Success
                ? match.Groups["parameters"].Value.Split(',', StringSplitOptions.TrimEntries)
                : null;

            // The export macros are defined once for each platform; the first definition is enough.
            Macros.TryAdd(name, new CMacro(name, parameters, match.Groups["body"].Value.Trim(), experimental));
        }

        var code = Preprocessor().Replace(text, "");
        ReadFunctions(code, experimental);

        var enums = Enum().Matches(code);
        Require(enums.Count == EnumKeyword().Count(code), "an enum");
        foreach (Match match in enums)
        {
            var members = new Dictionary<string, long>(StringComparer.Ordinal);
            var next = 0L;
            foreach (var item in match.Groups["body"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = item.Split('=', 2, StringSplitOptions.TrimEntries);
                var value = parts.Length == 2 ? (long)Evaluate(parts[1], members.ToDictionary(pair => pair.Key, pair => (BigInteger)pair.Value, StringComparer.Ordinal)) : next;
                members.Add(parts[0], value);
                next = value + 1;
            }

            Enums.Add(new CEnum(match.Groups["name"].Value, members, experimental));
        }

        var structs = Struct().Matches(code);
        foreach (Match match in structs)
        {
            var fields = match.Groups["body"].Value
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(Declaration)
                .ToArray();
            Structs.Add(new CStruct(match.Groups["name"].Value, fields, experimental));
        }

        foreach (Match match in OpaqueType().Matches(code))
        {
            Opaque.Add(match.Groups["name"].Value, experimental);
        }

        foreach (Match match in Callback().Matches(code))
        {
            var name = match.Groups["name"].Value;
            Callbacks.Add(name, new CFunction(name, match.Groups["return"].Value.Trim(), Parameters(match.Groups["parameters"].Value), experimental, null));
        }

        // Every typedef is one of the kinds above, so none goes unread.
        var read = enums.Count + structs.Count + OpaqueType().Count(code) + Callback().Count(code);
        Require(read == TypedefKeyword().Count(code), "a typedef");
    }

    private void ReadFunctions(string code, bool experimental)
    {
        var functions = Function().Matches(code);
        Require(functions.Count == ApiMacro().Count(code), "a function");
        foreach (Match match in functions)
        {
            Functions.Add(new CFunction(
                match.Groups["name"].Value,
                match.Groups["return"].Value.Trim(),
                Parameters(match.Groups["parameters"].Value),
                experimental,
                match.Groups["message"].Success ? match.Groups["message"].Value : null));
        }
    }

    private static CParameter[] Parameters(string list)
        => list.Trim() is "void" or "" ? [] : list.Split(',', StringSplitOptions.TrimEntries).Select(Declaration).ToArray();

    // "const void* src" is the type "const void*" and the name "src".
    private static CParameter Declaration(string declaration)
    {
        var name = LastName().Match(declaration);
        Require(name.Success && name.Index > 0, declaration);
        return new CParameter(declaration[..name.Index].Trim(), name.Value);
    }

    private static void Require(bool condition, string what)
    {
        if (!condition)
        {
            throw new InvalidDataException($"the headers declare {what} these tests cannot read");
        }
    }

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline, 10000)]
    private static partial Regex Comments();

    [GeneratedRegex(@"^[ \t]*#[ \t]*define[ \t]+(?<name>\w+)(?<open>\((?<parameters>[^)]*)\))?(?<body>[^\n]*)$", RegexOptions.Multiline, 10000)]
    private static partial Regex Define();

    [GeneratedRegex(@"^[ \t]*#[^\n]*$", RegexOptions.Multiline, 10000)]
    private static partial Regex Preprocessor();

    [GeneratedRegex(@"(?:\bZ(?:STD|DICT)_DEPRECATED\(""(?<message>[^""]*)""\)\s*)?\bZ(?:STD|DICT|STDERROR)LIB_(?:STATIC_)?API\s+(?<return>[^;(]+?)\s*\b(?<name>Z(?:STD|DICT)_\w+)\s*\((?<parameters>[^;{)]*)\)\s*;", RegexOptions.None, 10000)]
    private static partial Regex Function();

    [GeneratedRegex(@"\bZ(?:STD|DICT|STDERROR)LIB_(?:STATIC_)?API\b", RegexOptions.None, 10000)]
    private static partial Regex ApiMacro();

    [GeneratedRegex(@"\btypedef\s+enum\s*\{(?<body>[^{}]*)\}\s*(?<name>\w+)\s*;", RegexOptions.None, 10000)]
    private static partial Regex Enum();

    [GeneratedRegex(@"\benum\b", RegexOptions.None, 10000)]
    private static partial Regex EnumKeyword();

    [GeneratedRegex(@"\btypedef\s+struct(?:\s+\w+)?\s*\{(?<body>[^{}]*)\}\s*(?<name>\w+)\s*;", RegexOptions.None, 10000)]
    private static partial Regex Struct();

    [GeneratedRegex(@"\btypedef\s+(?:struct\s+\w+|ZSTD_\wCtx)\s+(?<name>\w+)\s*;", RegexOptions.None, 10000)]
    private static partial Regex OpaqueType();

    [GeneratedRegex(@"\btypedef\s+(?<return>[^;(]+?)\s*\(\s*\*\s*(?<name>\w+)\s*\)\s*\((?<parameters>[^;)]*)\)\s*;", RegexOptions.None, 10000)]
    private static partial Regex Callback();

    [GeneratedRegex(@"\btypedef\b", RegexOptions.None, 10000)]
    private static partial Regex TypedefKeyword();

    [GeneratedRegex(@"\w+$", RegexOptions.None, 10000)]
    private static partial Regex LastName();

    [GeneratedRegex(@"\s*(?:(?<number>0[xX][0-9a-fA-F]+|\d+)[uUlL]*|(?<name>\w+)|(?<operator><<|>>|<=|>=|==|!=|[-+*/()<>?:]))\s*", RegexOptions.None, 10000)]
    private static partial Regex Token();

    // The constant expressions of the headers: numbers, names, sizeof(size_t), casts to size_t and int, and C's operators.
    private sealed class Expression
    {
        private readonly CHeaders _headers;
        private readonly IReadOnlyDictionary<string, BigInteger>? _arguments;
        private readonly int _sizeOfSizeT;
        private readonly List<string> _tokens = [];
        private int _next;

        public Expression(CHeaders headers, string text, IReadOnlyDictionary<string, BigInteger>? arguments, int sizeOfSizeT)
        {
            _headers = headers;
            _arguments = arguments;
            _sizeOfSizeT = sizeOfSizeT;
            var at = 0;
            foreach (Match match in Token().Matches(text))
            {
                Require(match.Index == at, text);
                at += match.Length;
                _tokens.Add(match.Value.Trim());
            }

            Require(at == text.Length && _tokens.Count > 0, text);
        }

        public BigInteger Value()
        {
            var value = Conditional();
            Require(_next == _tokens.Count, string.Join(' ', _tokens));
            return value;
        }

        private string Peek(int ahead = 0) => _next + ahead < _tokens.Count ? _tokens[_next + ahead] : "";

        private string Take() => _tokens[_next++];

        private void Expect(string token) => Require(string.Equals(Take(), token, StringComparison.Ordinal), string.Join(' ', _tokens));

        private BigInteger Conditional()
        {
            var condition = Binary(0);
            if (Peek() is not "?")
            {
                return condition;
            }

            Take();
            var then = Conditional();
            Expect(":");
            var otherwise = Conditional();
            return condition.IsZero ? otherwise : then;
        }

        private static int Precedence(string token) => token switch
        {
            "==" or "!=" => 1,
            "<" or ">" or "<=" or ">=" => 2,
            "<<" or ">>" => 3,
            "+" or "-" => 4,
            "*" or "/" => 5,
            _ => 0,
        };

        private BigInteger Binary(int above)
        {
            var left = Unary();
            while (Precedence(Peek()) is var precedence && precedence > above)
            {
                var operation = Take();
                var right = Binary(precedence);
                left = operation switch
                {
                    "==" => left == right ? 1 : 0,
                    "!=" => left != right ? 1 : 0,
                    "<" => left < right ? 1 : 0,
                    ">" => left > right ? 1 : 0,
                    "<=" => left <= right ? 1 : 0,
                    ">=" => left >= right ? 1 : 0,
                    "<<" => left << (int)right,
                    ">>" => left >> (int)right,
                    "+" => left + right,
                    "-" => left - right,
                    "*" => left * right,
                    _ => left / right,
                };
            }

            return left;
        }

        private BigInteger Unary()
        {
            if (Peek() is "-")
            {
                Take();
                return -Unary();
            }

            if (Peek() is "(" && Peek(1) is "size_t" or "int" && Peek(2) is ")")
            {
                var size = Peek(1) is "size_t";
                _next += 3;
                var value = Unary();

                // A cast to int only narrows values that fit; one to size_t wraps.
                var modulus = BigInteger.One << (8 * _sizeOfSizeT);
                return size ? ((value % modulus) + modulus) % modulus : value;
            }

            var token = Take();
            if (token is "(")
            {
                var inner = Conditional();
                Expect(")");
                return inner;
            }

            if (token is "sizeof")
            {
                Expect("(");
                Expect("size_t");
                Expect(")");
                return _sizeOfSizeT;
            }

            if (char.IsAsciiDigit(token[0]))
            {
                var digits = token.TrimEnd('u', 'U', 'l', 'L');
                return digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                    ? BigInteger.Parse("0" + digits[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                    : BigInteger.Parse(digits, CultureInfo.InvariantCulture);
            }

            return Name(token);
        }

        private BigInteger Name(string name)
        {
            if (_arguments is not null && _arguments.TryGetValue(name, out var argument))
            {
                return argument;
            }

            if (name is "INT_MAX")
            {
                return int.MaxValue;
            }

            if (_headers.Macros.TryGetValue(name, out var macro))
            {
                return _headers.Evaluate(macro.Body, _arguments, _sizeOfSizeT);
            }

            var members = _headers.Enums.Where(type => type.Members.ContainsKey(name)).Select(type => type.Members[name]).ToArray();
            Require(members.Length == 1, name);
            return members[0];
        }
    }
}

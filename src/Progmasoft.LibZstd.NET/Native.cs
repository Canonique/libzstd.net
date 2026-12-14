// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Runtime.InteropServices;
using Progmasoft.InvokeLibZstd;
using Lib = Progmasoft.InvokeLibZstd.LibZstd;

namespace Progmasoft.LibZstd;

/// <summary>The handles of libzstd's objects, and turning its error codes into exceptions.</summary>
internal static unsafe class Native
{
    /// <summary>Returns <paramref name="result"/>, or throws when it is an error code.</summary>
    public static nuint Check(nuint result)
    {
        if (Lib.ZSTD_isError(result) != 0)
        {
            throw Error(result);
        }

        return result;
    }

    /// <summary>The exception of an error code.</summary>
    public static ZstdException Error(nuint result)
    {
        var code = (ZstdErrorCode)Lib.ZSTD_getErrorCode(result);
        var name = Marshal.PtrToStringUTF8((nint)Lib.ZSTD_getErrorName(result)) ?? code.ToString();
        return new ZstdException(code, name);
    }

    /// <summary>The exception of input that ends inside a frame.</summary>
    public static ZstdException Truncated()
        => new(ZstdErrorCode.SourceSizeWrong, "The input ends inside a zstd frame.");
}

/// <summary>A compression context.</summary>
internal sealed unsafe class CompressionHandle : SafeHandle
{
    public CompressionHandle()
        : base(IntPtr.Zero, ownsHandle: true)
    {
        SetHandle((nint)Lib.ZSTD_createCCtx());
        if (IsInvalid)
        {
            throw new ZstdException(ZstdErrorCode.MemoryAllocation, "libzstd could not create a compression context.");
        }
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    public ZSTD_CCtx* Pointer => (ZSTD_CCtx*)handle;

    protected override bool ReleaseHandle()
    {
        Lib.ZSTD_freeCCtx((ZSTD_CCtx*)handle);
        return true;
    }
}

/// <summary>A decompression context.</summary>
internal sealed unsafe class DecompressionHandle : SafeHandle
{
    public DecompressionHandle()
        : base(IntPtr.Zero, ownsHandle: true)
    {
        SetHandle((nint)Lib.ZSTD_createDCtx());
        if (IsInvalid)
        {
            throw new ZstdException(ZstdErrorCode.MemoryAllocation, "libzstd could not create a decompression context.");
        }
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    public ZSTD_DCtx* Pointer => (ZSTD_DCtx*)handle;

    protected override bool ReleaseHandle()
    {
        Lib.ZSTD_freeDCtx((ZSTD_DCtx*)handle);
        return true;
    }
}

/// <summary>A digested compression dictionary.</summary>
internal sealed unsafe class CompressionDictionaryHandle : SafeHandle
{
    public CompressionDictionaryHandle(ReadOnlySpan<byte> dictionary, int level)
        : base(IntPtr.Zero, ownsHandle: true)
    {
        fixed (byte* data = dictionary)
        {
            SetHandle((nint)Lib.ZSTD_createCDict(data, (nuint)dictionary.Length, level));
        }

        if (IsInvalid)
        {
            throw new ZstdException(ZstdErrorCode.DictionaryCorrupted, "libzstd could not load the dictionary.");
        }
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    public ZSTD_CDict* Pointer => (ZSTD_CDict*)handle;

    protected override bool ReleaseHandle()
    {
        Lib.ZSTD_freeCDict((ZSTD_CDict*)handle);
        return true;
    }
}

/// <summary>A digested decompression dictionary.</summary>
internal sealed unsafe class DecompressionDictionaryHandle : SafeHandle
{
    public DecompressionDictionaryHandle(ReadOnlySpan<byte> dictionary)
        : base(IntPtr.Zero, ownsHandle: true)
    {
        fixed (byte* data = dictionary)
        {
            SetHandle((nint)Lib.ZSTD_createDDict(data, (nuint)dictionary.Length));
        }

        if (IsInvalid)
        {
            throw new ZstdException(ZstdErrorCode.DictionaryCorrupted, "libzstd could not load the dictionary.");
        }
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    public ZSTD_DDict* Pointer => (ZSTD_DDict*)handle;

    protected override bool ReleaseHandle()
    {
        Lib.ZSTD_freeDDict((ZSTD_DDict*)handle);
        return true;
    }
}

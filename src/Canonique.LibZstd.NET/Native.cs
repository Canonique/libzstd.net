// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-FileCopyrightText: 2026 Canonique <contact@canonique.co>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Threading;
using Canonique.InvokeLibZstd;
using Lib = Canonique.InvokeLibZstd.LibZstd;

namespace Canonique.LibZstd;

/// <summary>Turning libzstd's error codes into exceptions.</summary>
internal static unsafe class Native
{
    // libzstd reads a prefix until the end of the frame, so writing over it silently gives a wrong frame or wrong data.
    public static void CheckApart(ReadOnlySpan<byte> prefix, ReadOnlySpan<byte> destination)
    {
        if (destination.Overlaps(prefix))
        {
            throw new ArgumentException("The destination overlaps the prefix.", nameof(destination));
        }
    }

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

/// <summary>A libzstd object, freed once its handle is closed and nothing holds it any more.</summary>
internal abstract class NativeHandle : SafeHandle
{
    protected NativeHandle()
        : base(IntPtr.Zero, ownsHandle: true)
    {
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    /// <summary>Whether the object was freed; closing alone does not free what is still held.</summary>
    public bool IsReleased { get; private set; }

    protected sealed override bool ReleaseHandle()
    {
        Free();
        IsReleased = true;
        return true;
    }

    /// <summary>Frees the object.</summary>
    protected abstract void Free();
}

/// <summary>
/// A context. It serves one operation at a time, is not freed while one runs, and keeps the dictionary it refers to
/// alive until it is freed itself, by <c>Dispose</c> or by the finalizer.
/// </summary>
internal abstract class ContextHandle : NativeHandle
{
    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Owned by ZstdDictionary; this holds one reference, taken with DangerousAddRef and given back in Free.")]
    private NativeHandle? _dictionary;
    private int _inUse;

    /// <summary>
    /// Holds the context for one operation. libzstd's contexts are not thread-safe, so a second thread is refused
    /// instead of corrupting memory, and a <c>Dispose</c> meanwhile frees the context only when the operation ends.
    /// </summary>
    public Lease Enter(object owner)
    {
        if (Interlocked.Exchange(ref _inUse, 1) != 0)
        {
            throw new InvalidOperationException($"This {owner.GetType().Name} is in use on another thread; it serves one at a time.");
        }

        var added = false;
        try
        {
            ObjectDisposedException.ThrowIf(IsClosed, owner);
            DangerousAddRef(ref added);
        }
        finally
        {
            if (!added)
            {
                Volatile.Write(ref _inUse, 0);
            }
        }

        return new Lease(this);
    }

    /// <summary>Takes a reference to <paramref name="dictionary"/> for as long as this context lives.</summary>
    protected void Keep(NativeHandle dictionary)
    {
        var added = false;
        dictionary.DangerousAddRef(ref added);
        _dictionary = dictionary;
    }

    protected sealed override void Free()
    {
        FreeContext();
        _dictionary?.DangerousRelease();
    }

    /// <summary>Frees the context itself.</summary>
    protected abstract void FreeContext();

    internal readonly ref struct Lease(ContextHandle context)
    {
        public void Dispose()
        {
            context.DangerousRelease();
            Volatile.Write(ref context._inUse, 0);
        }
    }
}

/// <summary>A compression context.</summary>
internal sealed unsafe class CompressionHandle : ContextHandle
{
    public CompressionHandle()
    {
        SetHandle((nint)Lib.ZSTD_createCCtx());
        if (IsInvalid)
        {
            throw new ZstdException(ZstdErrorCode.MemoryAllocation, "libzstd could not create a compression context.");
        }
    }

    public ZSTD_CCtx* Pointer => (ZSTD_CCtx*)handle;

    /// <summary>Compresses with <paramref name="dictionary"/> from now on.</summary>
    public void Use(ZstdDictionary dictionary)
    {
        if (dictionary.NeedsOwnCopy)
        {
            Load(dictionary);
            return;
        }

        var digested = dictionary.CompressionHandle;
        Keep(digested);
        Native.Check(Lib.ZSTD_CCtx_refCDict(Pointer, digested.Pointer));
    }

    /// <summary>
    /// Compresses with a copy of <paramref name="dictionary"/> from now on, digested with this context's own parameters,
    /// at the dictionary's level.
    /// </summary>
    public void Load(ZstdDictionary dictionary)
    {
        dictionary.ThrowIfDisposed();
        fixed (byte* data = dictionary.Data.Span)
        {
            Native.Check(Lib.ZSTD_CCtx_loadDictionary_advanced(Pointer, data, (nuint)dictionary.Data.Length,
                ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy, (ZSTD_dictContentType_e)dictionary.ContentType));
        }

        Native.Check(Lib.ZSTD_CCtx_setParameter(Pointer, ZSTD_cParameter.ZSTD_c_compressionLevel, dictionary.Level));

        // libzstd digests at the first frame: an empty one now, so a corrupted dictionary fails here as a shared one does.
        var frame = stackalloc byte[64];
        Native.Check(Lib.ZSTD_compress2(Pointer, frame, 64, null, 0));
    }

    protected override void FreeContext() => Lib.ZSTD_freeCCtx(Pointer);
}

/// <summary>A decompression context.</summary>
internal sealed unsafe class DecompressionHandle : ContextHandle
{
    public DecompressionHandle()
    {
        SetHandle((nint)Lib.ZSTD_createDCtx());
        if (IsInvalid)
        {
            throw new ZstdException(ZstdErrorCode.MemoryAllocation, "libzstd could not create a decompression context.");
        }
    }

    public ZSTD_DCtx* Pointer => (ZSTD_DCtx*)handle;

    /// <summary>Decompresses with <paramref name="dictionary"/> from now on.</summary>
    public void Use(ZstdDictionary dictionary)
    {
        if (dictionary.NeedsOwnCopy)
        {
            dictionary.ThrowIfDisposed();
            fixed (byte* data = dictionary.Data.Span)
            {
                Native.Check(Lib.ZSTD_DCtx_loadDictionary_advanced(Pointer, data, (nuint)dictionary.Data.Length,
                    ZSTD_dictLoadMethod_e.ZSTD_dlm_byCopy, (ZSTD_dictContentType_e)dictionary.ContentType));
            }

            return;
        }

        var digested = dictionary.DecompressionHandle;
        Keep(digested);
        Native.Check(Lib.ZSTD_DCtx_refDDict(Pointer, digested.Pointer));
    }

    protected override void FreeContext() => Lib.ZSTD_freeDCtx(Pointer);
}

/// <summary>A digested compression dictionary.</summary>
internal sealed unsafe class CompressionDictionaryHandle : NativeHandle
{
    public CompressionDictionaryHandle(ReadOnlySpan<byte> dictionary, int level)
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

    public ZSTD_CDict* Pointer => (ZSTD_CDict*)handle;

    protected override void Free() => Lib.ZSTD_freeCDict(Pointer);
}

/// <summary>A digested decompression dictionary.</summary>
internal sealed unsafe class DecompressionDictionaryHandle : NativeHandle
{
    public DecompressionDictionaryHandle(ReadOnlySpan<byte> dictionary)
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

    public ZSTD_DDict* Pointer => (ZSTD_DDict*)handle;

    protected override void Free() => Lib.ZSTD_freeDDict(Pointer);
}

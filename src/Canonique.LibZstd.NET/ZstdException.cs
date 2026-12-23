// SPDX-FileCopyrightText: 2026 Progmasoft <support@progmasoft.com>
// SPDX-License-Identifier: BSD-3-Clause

using System;
using System.IO;

namespace Canonique.LibZstd;

/// <summary>An error libzstd reported, or input that is not whole zstd data.</summary>
public class ZstdException : IOException
{
    /// <summary>Creates an exception with no error code.</summary>
    public ZstdException()
    {
    }

    /// <summary>Creates an exception with a message and no error code.</summary>
    /// <param name="message">What went wrong.</param>
    public ZstdException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message, no error code, and the exception that caused it.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public ZstdException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception for a libzstd error code.</summary>
    /// <param name="errorCode">The error.</param>
    /// <param name="message">What went wrong.</param>
    public ZstdException(ZstdErrorCode errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    /// <summary>The error libzstd reported; <see cref="ZstdErrorCode.None"/> when it did not report one.</summary>
    public ZstdErrorCode ErrorCode { get; }
}

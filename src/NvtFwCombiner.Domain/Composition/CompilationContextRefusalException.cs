// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Typed refusal when an operation requires authority absent from the compiled context.</summary>
public sealed class CompilationContextRefusalException : ArgumentException
{
    /// <summary>Creates a context refusal with the default stable code.</summary>
    public CompilationContextRefusalException()
        : this(CompositionIssueCodes.CompilationContextUnsupported, "The compiled context does not provide the required authority.")
    {
    }

    /// <summary>Creates a context refusal with a caller-provided message.</summary>
    public CompilationContextRefusalException(string message)
        : this(CompositionIssueCodes.CompilationContextUnsupported, message)
    {
    }

    /// <summary>Creates a context refusal retaining its original cause.</summary>
    public CompilationContextRefusalException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = CompositionIssueCodes.CompilationContextUnsupported;
    }

    /// <summary>Creates one stable context-admission failure.</summary>
    public CompilationContextRefusalException(string code, string message, string? parameterName = null)
        : base(message, parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    /// <summary>Stable refusal identifier, independent of rendered text.</summary>
    public string Code { get; }
}

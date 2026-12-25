namespace NvtFwCombiner.Application.Diagnostics;

/// <summary>The completed process-lifetime built-in admission decision, never an inferred file state.</summary>
public enum BuiltInProfileAdmissionSource
{
    /// <summary>The embedded IC tree and receipt passed admission in this executable.</summary>
    EmbeddedIc,
}

/// <summary>Immutable observation only; it cannot authorize loading or constructing bundles.</summary>
public sealed record BuiltInProfileAdmission
{
    /// <summary>Creates a closed source fact.</summary>
    public BuiltInProfileAdmission(BuiltInProfileAdmissionSource source)
    {
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source));
        }
        Source = source;
    }

    /// <summary>Actual source selected by the registry.</summary>
    public BuiltInProfileAdmissionSource Source { get; }
    /// <summary>Stable protocol token.</summary>
    public string SourceToken => Source switch
    {
        BuiltInProfileAdmissionSource.EmbeddedIc => "embedded-ic",
        _ => throw new InvalidOperationException("Invalid admission observation."),
    };
}

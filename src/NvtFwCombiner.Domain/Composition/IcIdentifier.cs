namespace NvtFwCombiner.Domain.Composition;

/// <summary>Canonicalizes one IC identifier shared by all client and compiler paths.</summary>
public static class IcIdentifier
{
    /// <summary>Returns the trimmed, uppercase identifier with one NT prefix.</summary>
    public static string Normalize(string icId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        string trimmed = icId.Trim().ToUpperInvariant();
        return trimmed.StartsWith("NT", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : $"NT{trimmed}";
    }
}

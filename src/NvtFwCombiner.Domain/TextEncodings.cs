namespace NvtFwCombiner.Domain;

/// <summary>Shared text encodings for admitted documents and reports.</summary>
public static class TextEncodings
{
    /// <summary>BOM-free UTF-8 that rejects invalid byte sequences and unpaired surrogates.</summary>
    public static System.Text.Encoding StrictUtf8 { get; } = new System.Text.UTF8Encoding(false, true);
}

namespace NvtFwCombiner.Application.Composition;

/// <summary>Where one run delivers its output: nowhere (Preview), loose files, or one bundle folder.</summary>
public abstract record RunDestination
{
    private RunDestination() { }

    /// <summary>Whether the run commits output.</summary>
    public bool IsBuild => this is not Preview;

    /// <summary>A run that writes nothing.</summary>
    /// <param name="NameOverride">Plain caller-selected filename, or null for the automatic name.</param>
    public sealed record Preview(string? NameOverride = null) : RunDestination;

    /// <summary>A Build that writes separate files.</summary>
    /// <param name="Primary">Primary output target.</param>
    /// <param name="AdditionalDelivery">Target of the compiled additional delivery, when requested.</param>
    public sealed record Loose(OutputTarget Primary, OutputTarget? AdditionalDelivery = null) : RunDestination;

    /// <summary>A Build that writes one atomic output-and-accepted-sources folder.</summary>
    /// <param name="Intent">Accepted folder intent.</param>
    public sealed record Bundle(CompositionOutputBundleIntent Intent) : RunDestination;
}

/// <summary>One loose output file, named by the caller or by the compiled naming rule at run time.</summary>
public abstract record OutputTarget
{
    private OutputTarget(string directory) { Directory = directory; }

    /// <summary>Directory that receives the file.</summary>
    public string Directory { get; }

    /// <summary>A file whose name the compiled naming rule renders at run time.</summary>
    public sealed record Automatic(string Directory) : OutputTarget(Directory);

    /// <summary>A file whose name the caller selected.</summary>
    public sealed record Explicit(string Directory, string FileName) : OutputTarget(Directory);

    /// <summary>Creates a target from a selected full path; an automatic name keeps only its directory.</summary>
    public static OutputTarget FromPath(string path, bool usesAutomaticName = false)
    {
        string? directory = Path.GetDirectoryName(path);
        string fileName = Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(fileName)
            ? throw new ArgumentException("Build output path must include a directory and file name.", nameof(path))
            : usesAutomaticName ? new Automatic(directory) : new Explicit(directory, fileName);
    }
}

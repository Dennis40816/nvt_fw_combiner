using System.Text.RegularExpressions;
using Xunit.Sdk;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Limits managed child-process mechanics to the shared transport owner.</summary>
public sealed partial class HostInfrastructureBoundaryTests
{
    private const string ManagedProcessTransportDirectory =
        "src/NvtFwCombiner.VersionManagement.Infrastructure";
    private const string ManagedProcessTransportOwner =
        ManagedProcessTransportDirectory + "/VersionManagement/ManagedProcessTransport.cs";

    /// <summary>Contained starts, local pipe-end cleanup and process disposal each have one implementation.</summary>
    [Fact]
    public void ManagedProcessMechanicsHaveOneTransportOwner()
    {
        IEnumerable<(string Path, string Source)> sources = Directory.EnumerateFiles(
                Path.Combine(Root.FullName, ManagedProcessTransportDirectory),
                "*.cs",
                SearchOption.AllDirectories)
            .Where(path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))
            .Select(path => Path.GetRelativePath(Root.FullName, path).Replace('\\', '/'))
            .Select(path => (path, ReadText(path)));

        AssertManagedProcessMechanicsOwner(sources);
    }

    /// <summary>The production guard rejects a new owner or a repeated implementation inside the owner.</summary>
    [Theory]
    [InlineData("ProcessLaunchGate . StartContained(info, handles, validate);", false)]
    [InlineData("pipe . DisposeLocalCopyOfClientHandle ();", false)]
    [InlineData("Process? child; child?.Dispose();", false)]
    [InlineData("Process child; using (child) { }", false)]
    [InlineData("using Process child = Acquire();", false)]
    [InlineData("ProcessLaunchGate.StartContained(info, handles, validate);", true)]
    [InlineData("pipe.DisposeLocalCopyOfClientHandle();", true)]
    [InlineData("Process? process; process?.Dispose();", true)]
    public void ManagedProcessMechanicsGuardRejectsRegrowth(string extraSource, bool insideOwner)
    {
        const string ownerSource = "ProcessLaunchGate.StartContained(info, handles, validate); " +
            "pipe.DisposeLocalCopyOfClientHandle(); Process? process; process?.Dispose();";
        string path = insideOwner ? ManagedProcessTransportOwner : "VersionManagement/Duplicate.cs";
        (string Path, string Source)[] sources =
            [(ManagedProcessTransportOwner, ownerSource), (path, extraSource)];

        _ = Assert.ThrowsAny<XunitException>(() => AssertManagedProcessMechanicsOwner(sources));
    }

    private static void AssertManagedProcessMechanicsOwner(IEnumerable<(string Path, string Source)> sources)
    {
        List<(string Path, string Mechanic)> references = [];
        foreach ((string path, string source) in sources)
        {
            references.AddRange(ManagedProcessStartRule().Matches(source)
                .Select(_ => (path, "start")));
            references.AddRange(ManagedPipeCleanupRule().Matches(source)
                .Select(_ => (path, "pipe")));
            HashSet<string> processNames = [.. ManagedProcessDeclarationRule().Matches(source)
                .Select(match => match.Groups["name"].Value)];
            references.AddRange(ManagedProcessDisposalRule().Matches(source)
                .Where(match => processNames.Contains(match.Groups["name"].Value))
                .Select(_ => (path, "dispose")));
        }

        (string Path, string Mechanic)[] expected =
        [
            (ManagedProcessTransportOwner, "dispose"),
            (ManagedProcessTransportOwner, "pipe"),
            (ManagedProcessTransportOwner, "start"),
        ];
        Assert.Equal(expected, references.OrderBy(reference => reference.Path, StringComparer.Ordinal)
            .ThenBy(reference => reference.Mechanic, StringComparer.Ordinal));
    }

    [GeneratedRegex(@"\bProcessLaunchGate\s*\.\s*StartContained\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ManagedProcessStartRule();

    [GeneratedRegex(@"\.\s*DisposeLocalCopyOfClientHandle\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ManagedPipeCleanupRule();

    [GeneratedRegex(@"\bProcess\s*\??\s+(?<name>\w+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ManagedProcessDeclarationRule();

    [GeneratedRegex(
        @"\b(?<name>\w+)\s*\??\s*\.\s*Dispose\s*\(|\busing\s*\(\s*(?<name>\w+)\s*\)|\busing\s+Process\s*\??\s+(?<name>\w+)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex ManagedProcessDisposalRule();
}

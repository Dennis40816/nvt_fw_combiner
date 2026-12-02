// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents another durable JSON byte writer in the version-manager infrastructure.</summary>
public sealed class DurableJsonStateWriterBoundaryTests
{
    /// <summary>Only the shared writer may own a write-through temporary file and rename sequence.</summary>
    [Fact]
    public void DurableJsonStateWritingHasOneOwner()
    {
        string infrastructureRoot = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.VersionManagement.Infrastructure",
            "VersionManagement");
        string[] writerOwners =
        [
            .. Directory.EnumerateFiles(infrastructureRoot, "*.cs", SearchOption.AllDirectories)
                .Select(path => (
                    Path: Path.GetRelativePath(infrastructureRoot, path).Replace('\\', '/'),
                    Source: File.ReadAllText(path)))
                .Where(source => source.Source.Contains("FileOptions.WriteThrough", StringComparison.Ordinal) &&
                    source.Source.Contains("File.Move(", StringComparison.Ordinal))
                .Select(source => source.Path)
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(["DurableJsonStateFileWriter.cs"], writerOwners);
    }
}

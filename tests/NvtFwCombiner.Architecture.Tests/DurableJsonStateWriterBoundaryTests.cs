// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents another durable JSON byte writer in the version-manager infrastructure.</summary>
public sealed class DurableJsonStateWriterBoundaryTests
{
    /// <summary>Only the shared writer may own a write-through temporary file and rename sequence.</summary>
    [Fact]
    public void DurableJsonStateWritingHasOneOwner()
    {
        const string directory = "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/";
        string[] stores = ["JsonVersionManagerStateStore.cs", "JsonLauncherBootstrapStateStore.cs"];
        foreach (string store in stores)
        {
            string source = ReadText(directory + store);
            AssertContainsAll(source, "using Nvt.Core.IO;", "await AtomicOutput.WriteBytesAsync(_path, bytes, cancellationToken)");
            AssertDoesNotContainAny(source, "FileOptions.WriteThrough", "File.Write", "FileStream(");
        }

        AssertDoesNotContainAny(ReadProductionSources("NvtFwCombiner.VersionManagement.Infrastructure"),
            "class AtomicOutput", "class DurableJsonStateFileWriter", "File.Move(");
    }
}

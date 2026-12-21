// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Exercises closed resource custody and every typed refusal category.</summary>
public sealed partial class BuiltInIcTreeSourceRefusalTests
{
    private const string Path = "ic/nt51917.yaml";
    private const string Name = BuiltInIcTreeSource.ResourcePrefix + Path;

    /// <summary>A locked member absent from the inventory is refused.</summary>
    [Fact]
    public void MissingMemberFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        _ = fixture.Resources.Remove(Name);
        Refusal(fixture, BuiltInIcTreeRefusalCode.MissingResource);
    }

    /// <summary>A declared resource without a stream is refused.</summary>
    [Fact]
    public void MissingStreamFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.OpenOverride = name => name == Name ? null : new MemoryStream(fixture.Resources[name], false);
        Refusal(fixture, BuiltInIcTreeRefusalCode.MissingResource);
    }

    /// <summary>A file outside the receipt is refused.</summary>
    [Fact]
    public void ExtraMemberFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace("ic/extra.yaml", []);
        Refusal(fixture, BuiltInIcTreeRefusalCode.ExtraResource);
    }

    /// <summary>Repeated resource names are refused before opening members.</summary>
    [Fact]
    public void DuplicateMemberFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.NamesOverride = [.. fixture.Resources.Keys, Name];
        Refusal(fixture, BuiltInIcTreeRefusalCode.DuplicateName);
    }

    /// <summary>Case collisions and wrong-case spellings cannot alias a locked path.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CaseVariantFailsClosed(bool keepOriginal)
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace("ic/NT51917.yaml", fixture.Resources[Name]);
        fixture.NamesOverride = [.. fixture.Resources.Keys.Where(name => keepOriginal || name != Name)];

        Refusal(fixture, BuiltInIcTreeRefusalCode.CaseCollision);
    }

    /// <summary>Resource logical names must be canonical forward-slash relative paths.</summary>
    [Theory]
    [InlineData("ic/../escape.yaml")]
    [InlineData("ic\\wrong.yaml")]
    [InlineData("/absolute.yaml")]
    [InlineData("ic//empty.yaml")]
    public void InvalidLogicalNameFailsClosed(string path)
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace(path, []);
        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidName);
    }

    /// <summary>Invalid UTF-8 is rejected rather than decoded with replacement characters.</summary>
    [Fact]
    public void InvalidUtf8FailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace(Path, [0xc3, 0x28]);
        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidUtf8);
    }

    /// <summary>A file above the inclusive raw-byte bound is refused.</summary>
    [Fact]
    public void OversizedFileFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace(Path, new byte[BuiltInIcTreeSource.MaximumFileBytes + 1]);
        Refusal(fixture, BuiltInIcTreeRefusalCode.FileTooLarge);
    }

    /// <summary>A tree above the aggregate bound is refused even if individual files fit.</summary>
    [Fact]
    public void OversizedTreeFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        string[] names = [.. fixture.Resources.Keys.Where(static name => name.StartsWith(
            BuiltInIcTreeSource.ResourcePrefix, StringComparison.Ordinal)).Take(9)];
        Array.ForEach(names, name => fixture.Resources[name] = new byte[BuiltInIcTreeSource.MaximumFileBytes]);
        Refusal(fixture, BuiltInIcTreeRefusalCode.TreeTooLarge);
    }

    /// <summary>A byte change cannot reuse the formatter's locked identity.</summary>
    [Fact]
    public void ChangedSourceFailsHashAdmission()
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace(Path, Encoding.UTF8.GetBytes("schema-version: 1\nic: [\"changed\"]\n"));
        Refusal(fixture, BuiltInIcTreeRefusalCode.HashMismatch);
    }

    /// <summary>Schema changes are bound by the assembly receipt despite not being lock entries.</summary>
    [Fact]
    public void ChangedSchemaFailsHashAdmission()
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace("schema/ic.schema.json", [123, 125]);
        Refusal(fixture, BuiltInIcTreeRefusalCode.HashMismatch);
    }

    /// <summary>Malformed locks are rejected using the existing restricted reader.</summary>
    [Theory]
    [InlineData("-\n  path: \"ic/nt51917.yaml\"\n  sha256: \"wrong\"\n  uses: []\n", "ic/nt51917.yaml")]
    [InlineData("-\n  path: \"ic/extra.yaml\"\n  sha256: \"wrong\"\n  uses: []\n", "ic/extra.yaml")]
    [InlineData("bad: [\n", "ic-files.lock.yaml")]
    public void InvalidLockFailsClosed(string text, string path)
    {
        IcTreeResourceFixture fixture = new();
        fixture.ReplaceAndReseal("ic-files.lock.yaml", text);

        BuiltInIcTreeCaptureResult result = fixture.Source().Capture();

        Assert.Null(result.Capture);
        Assert.Equal(new BuiltInIcTreeRefusal(BuiltInIcTreeRefusalCode.InvalidLock, path), result.Refusal);
    }

    /// <summary>A malformed receipt cannot be interpreted as an empty or trusted tree.</summary>
    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{")]
    public void InvalidReceiptFailsClosed(string text)
    {
        IcTreeResourceFixture fixture = new();
        fixture.Resources[BuiltInIcTreeSource.ReceiptName] = Encoding.UTF8.GetBytes(text);
        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>Duplicate JSON keys are rejected by the existing strict JSON owner.</summary>
    [Fact]
    public void DuplicateReceiptPropertyFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        string receipt = Encoding.UTF8.GetString(fixture.Resources[BuiltInIcTreeSource.ReceiptName]);
        fixture.Resources[BuiltInIcTreeSource.ReceiptName] = Encoding.UTF8.GetBytes(
            receipt.Insert(receipt.IndexOf('{', StringComparison.Ordinal) + 1, "\"SchemaVersion\":1,"));
        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>The per-file byte bound is inclusive.</summary>
    [Fact]
    public void ExactFileLimitReachesHashAdmission()
    {
        IcTreeResourceFixture fixture = new();
        fixture.Replace(Path, new byte[BuiltInIcTreeSource.MaximumFileBytes]);
        // Isolate the per-file boundary from growth of the embedded tree.
        fixture.OpenOverride = name => new MemoryStream(
            name is Name or BuiltInIcTreeSource.ReceiptName ? fixture.Resources[name] : [], false);
        Refusal(fixture, BuiltInIcTreeRefusalCode.HashMismatch);
    }

    /// <summary>Resource IO failures return a stable refusal.</summary>
    [Fact]
    public void ResourceReadFailureFailsClosed()
    {
        IcTreeResourceFixture fixture = new()
        {
            OpenOverride = static _ => throw new IOException("Synthetic resource failure."),
        };
        Refusal(fixture, BuiltInIcTreeRefusalCode.ReadFailure);
    }

    /// <summary>A failed capture is retained without retry when the provider changes.</summary>
    [Fact]
    public void RefusalIsImmutableAndNeverRetried()
    {
        IcTreeResourceFixture fixture = new();
        byte[] original = fixture.Resources[Name];
        fixture.Replace(Path, []);
        BuiltInIcTreeSource source = fixture.Source();
        BuiltInIcTreeCaptureResult first = source.Capture();
        int reads = fixture.ReadCount;
        fixture.Replace(Path, original);

        Assert.Same(first, source.Capture());
        Assert.NotNull(first.Refusal);
        Assert.Equal(reads, fixture.ReadCount);
    }

    /// <summary>Asserts a failed capture and its expected refusal code.</summary>
    internal static void Refusal(IcTreeResourceFixture fixture, BuiltInIcTreeRefusalCode code)
    {
        BuiltInIcTreeCaptureResult result = fixture.Source().Capture();
        Assert.Null(result.Capture);
        Assert.Equal(code, Assert.IsType<BuiltInIcTreeRefusal>(result.Refusal).Code);
    }
}

// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Infrastructure.Tests.VersionManagement;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcReload;
using NvtFwCombiner.Profiles.IcOverrides;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Checks embedded parity, canonical identities, provenance and single capture.</summary>
[Collection(nameof(ReadyProbeProcessSerialGroup))]
public sealed partial class BuiltInIcTreeSourceTests
{
    /// <summary>The embedded inventory and contents equal the entire repository tree.</summary>
    [Fact]
    public void EmbeddedTreeEqualsRepositoryTreeAndLoadedCatalog()
    {
        IcTreeResourceFixture fixture = new();
        BuiltInIcTreeCapture embedded = IcTreeResourceFixture.Success(fixture.Source().Capture());
        Dictionary<string, byte[]> repository = IcTreeResourceFixture.RepositoryResources();
        BuiltInIcTreeSource source = new(new BuiltInIcResourceAccess(
            () => [.. repository.Keys], name => new MemoryStream(repository[name], false)));
        BuiltInIcTreeCapture disk = IcTreeResourceFixture.Success(source.Capture());

        Assert.Equal(repository.Keys.Order(StringComparer.Ordinal), fixture.Resources.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(disk.Identity, embedded.Identity);
        Assert.Equal<IcFileSource>(disk.Files, embedded.Files);
        Assert.Equal(disk.LockedFileHashes.OrderBy(static pair => pair.Key, StringComparer.Ordinal),
            embedded.LockedFileHashes.OrderBy(static pair => pair.Key, StringComparer.Ordinal));
        Assert.Equivalent(IcTreeResourceFixture.Catalog(disk), IcTreeResourceFixture.Catalog(embedded), strict: true);
    }

    /// <summary>Records measured canonical sizes independently of checkout newline style.</summary>
    [Fact]
    public void CurrentTreeFitsExplicitRawByteLimits()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        long[] sizes = [.. capture.Sources.Select(static source => (long)Encoding.UTF8.GetByteCount(source.Text))];
        long lockSize = Encoding.UTF8.GetByteCount(Encoding.UTF8.GetString(
            IcTreeResourceFixture.EmbeddedResources()[BuiltInIcTreeSource.ResourcePrefix + "ic-files.lock.yaml"])
            .Replace("\r\n", "\n", StringComparison.Ordinal));

        Assert.Equal(85, capture.Identity.FileCount);
        Assert.InRange(sizes.Sum() + lockSize, 1, BuiltInIcTreeSource.MaximumTreeBytes);
        Assert.All(sizes, static size => Assert.InRange(size, 1, BuiltInIcTreeSource.MaximumFileBytes));
        Assert.InRange(capture.RawByteCount, 1, BuiltInIcTreeSource.MaximumTreeBytes);
    }

    /// <summary>LF and CRLF have the same H1/H3 and full typed catalog in both cultures.</summary>
    [Theory]
    [InlineData("tr-TR")]
    [InlineData("de-DE")]
    public void NewlinesAndCulturePreserveIdentityAndCatalog(string culture)
    {
        IcTreeResourceFixture lf = Newlines("\n");
        IcTreeResourceFixture crlf = Newlines("\r\n");
        IcRuleCatalog baseline;
        using (CultureScope invariant = new(string.Empty))
        {
            baseline = IcTreeResourceFixture.Catalog(IcTreeResourceFixture.Success(lf.Source().Capture()));
        }

        using CultureScope scope = new(culture);
        BuiltInIcTreeCapture first = IcTreeResourceFixture.Success(lf.Source().Capture());
        BuiltInIcTreeCapture second = IcTreeResourceFixture.Success(crlf.Source().Capture());

        Assert.Equal(first.Identity, second.Identity);
        Assert.Equal<IcFileSource>(first.Files, second.Files);
        Assert.Equal(first.UnitHashes.OrderBy(static pair => pair.Key, StringComparer.Ordinal),
            second.UnitHashes.OrderBy(static pair => pair.Key, StringComparer.Ordinal));
        Assert.Equivalent(baseline, IcTreeResourceFixture.Catalog(first), strict: true);
        Assert.Equivalent(baseline, IcTreeResourceFixture.Catalog(second), strict: true);
        Assert.NotEqual(SHA256.HashData(lf.Resources[BuiltInIcTreeSource.ResourcePrefix + "ic/nt51917.yaml"]),
            SHA256.HashData(crlf.Resources[BuiltInIcTreeSource.ResourcePrefix + "ic/nt51917.yaml"]));
    }

    /// <summary>Capture and catalog loading never resolve schemas through the working directory.</summary>
    [Fact]
    public void OutsideRepositoryWorkingDirectoryLoadsTheSameCatalog()
    {
        BuiltInIcTreeCapture expected = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        using TempWorkspace workspace = TempWorkspace.Create();
        string previous = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = workspace.Root;
            BuiltInIcTreeCapture actual = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
            Assert.Equal(expected.Identity, actual.Identity);
            Assert.Equivalent(IcTreeResourceFixture.Catalog(expected), IcTreeResourceFixture.Catalog(actual), strict: true);
        }
        finally
        {
            Environment.CurrentDirectory = previous;
        }
    }

    /// <summary>Concurrent first callers share one read of each resource and one result instance.</summary>
    [Fact]
    public async Task ConcurrentFirstAccessCapturesExactlyOnce()
    {
        IcTreeResourceFixture fixture = new();
        BuiltInIcTreeSource source = fixture.Source();
        TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<BuiltInIcTreeCaptureResult>[] callers = [.. Enumerable.Range(0, 16).Select(_ => Task.Run(async () =>
        {
            await start.Task;
            return source.Capture();
        }))];
        start.SetResult();
        BuiltInIcTreeCaptureResult[] results = await Task.WhenAll(callers);

        Assert.All(results, result => Assert.Same(results[0], result));
        _ = IcTreeResourceFixture.Success(results[0]);
        Assert.Equal(1, fixture.EnumerationCount);
        Assert.Equal(86, fixture.ReadCount);
        Assert.Equal(1, fixture.MaximumReadsPerResource);
        Assert.Same(BuiltInIcTreeSource.Instance.Capture(), BuiltInIcTreeSource.Instance.Capture());
    }

    /// <summary>Identity travels with existing origins while same-content user files stay modified.</summary>
    [Fact]
    public void BaselineIdentityUsesExistingOriginsAndModifiedPolicy()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        IcTreeUpdateResult created = capture.CreateSnapshot([]);
        Assert.True(created.Succeeded, string.Join(";", created.Issues));
        IcTreeSnapshot baseline = Assert.IsType<IcTreeSnapshot>(created.Snapshot);
        IcFileSource user = capture.Sources.First(static source => source.Path == "ic/nt51917.yaml");
        IcTreeUpdateResult changed = IcTreeReloader.Recompute(baseline, [new IcUserFileChange(user.Path, user.Text)]);
        Assert.True(changed.Succeeded, string.Join(";", changed.Issues));
        IcTreeSnapshot modified = Assert.IsType<IcTreeSnapshot>(changed.Snapshot);

        Assert.Equal(capture.Identity, baseline.BuiltInIdentity);
        Assert.All(baseline.Units.Values, unit => Assert.False(unit.IsUserModified));
        Assert.All(baseline.Units.Values.SelectMany(static unit => unit.SourceOrigins.Values),
            origin => Assert.Equal(capture.Identity, origin.BuiltInIdentity));
        Assert.All(baseline.Units.Values.SelectMany(static unit => unit.ValueOrigins.Values),
            origin => Assert.Equal(capture.Identity, origin.BuiltInIdentity));
        Assert.Equal(capture.Identity, modified.BuiltInIdentity);
        Assert.True(modified.Units["NT51917"].IsUserModified);
        Assert.Equal(IcValueOriginKind.UserFile, modified.Units["NT51917"].SourceOrigins[user.Path].Kind);
        Assert.Null(modified.Units["NT51917"].SourceOrigins[user.Path].BuiltInIdentity);
        IcTreeUpdateResult reverted = IcTreeReloader.Recompute(modified, [new IcUserFileChange(user.Path, null)]);
        Assert.True(reverted.Succeeded, string.Join(";", reverted.Issues));
        Assert.False(Assert.IsType<IcTreeSnapshot>(reverted.Snapshot).Units["NT51917"].IsUserModified);
    }

    /// <summary>An admitted override retains baseline identity and uses existing override provenance.</summary>
    [Fact]
    public void OverrideRetainsBaselineIdentityWithoutAnotherModifiedFlag()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        IcTreeUpdateResult created = capture.CreateSnapshot([]);
        Assert.True(created.Succeeded, string.Join(";", created.Issues));
        IcTreeSnapshot baseline = Assert.IsType<IcTreeSnapshot>(created.Snapshot);
        IcSnapshotUnit unit = baseline.Units["NT51917"];
        IcLayout layout = unit.Facts.Layouts.Values.OrderBy(static item => item.Id, StringComparer.Ordinal).First(static item => item.Regions.Count != 0);
        IcRegion region = layout.Regions.Values.OrderBy(static item => item.Id, StringComparer.Ordinal).First();
        IcFileSource source = new("overrides/local.yaml", $$"""
            schema-version: 1
            base:
              -
                ic: "NT51917"
                sha256: "{{capture.UnitHashes["NT51917"]}}"
            entries:
              -
                ic: "NT51917"
                layout: "{{layout.Id}}"
                region: "{{region.Id}}"
                property: "access"
                value: "{{region.Access}}"
                reason: "Exercise provenance with an unchanged scalar."
            """);

        IcTreeUpdateResult applied = IcOverrideApplier.Apply(baseline, source);

        Assert.True(applied.Succeeded, string.Join(";", applied.Issues));
        IcTreeSnapshot updated = Assert.IsType<IcTreeSnapshot>(applied.Snapshot);
        IcSnapshotUnit changed = updated.Units["NT51917"];
        Assert.True(changed.IsUserModified);
        Assert.Equal(capture.Identity, updated.BuiltInIdentity);
        Assert.Equal(source.Path, Assert.Single(changed.Overrides).SourcePath);
        Assert.All(changed.ValueOrigins.Values.Where(static origin => origin.Kind == IcValueOriginKind.Override),
            static origin => Assert.Null(origin.BuiltInIdentity));
        Assert.Contains(changed.ValueOrigins.Values, origin => origin.Kind == IcValueOriginKind.Override && origin.SourcePath == source.Path);
        Assert.All(changed.SourceOrigins.Values, origin => Assert.Equal(capture.Identity, origin.BuiltInIdentity));
    }

    private static IcTreeResourceFixture Newlines(string newline)
    {
        IcTreeResourceFixture fixture = new();
        KeyValuePair<string, byte[]>[] resources = [.. fixture.Resources];
        foreach ((string name, byte[] bytes) in resources)
        {
            fixture.Resources[name] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes)
                .Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", newline, StringComparison.Ordinal));
        }

        fixture.ResealRawFiles();
        return fixture;
    }

    private sealed class CultureScope : IDisposable
    {
        private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
        private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

        internal CultureScope(string name)
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _uiCulture;
        }
    }
}

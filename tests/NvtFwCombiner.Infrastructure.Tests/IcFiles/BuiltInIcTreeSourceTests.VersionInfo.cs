// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;
using NvtFwCombiner.Profiles.IcReload;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Reload and overrides retain the loader's per-IC version expansion.</summary>
public sealed partial class BuiltInIcTreeSourceTests
{
    /// <summary>A user IC edit and first load bind the same version declaration.</summary>
    [Fact]
    public void UserVersionInfoReloadMatchesFirstLoad()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        IcTreeSnapshot baseline = RequireSnapshot(capture.CreateSnapshot([]));
        IcFileSource original = Assert.Single(capture.Sources, static source => source.Path == "ic/nt51923.yaml");
        string changed = original.Text.Replace("offset: \"0x14\"", "offset: \"0x15\"", StringComparison.Ordinal);
        Assert.NotEqual(original.Text, changed);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(baseline, [new IcUserFileChange(original.Path, changed)]);
        IcTreeSnapshot reloaded = RequireSnapshot(result);
        IcFileResult<IcRuleCatalog>.Success firstLoad = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(
            IcFileTreeLoader.Load(capture.Sources.Select(source => source.Path == original.Path ? source with { Text = changed } : source)));

        Assert.Equal<string>([original.Path], result.RecomputedIcPaths);
        Assert.Equivalent(firstLoad.Value.Ics[original.Path], reloaded.Units["NT51923"].Facts, strict: true);
        Assert.True(reloaded.Units["NT51923"].IsUserModified);
        Assert.Same(baseline.Units["NT51917"], reloaded.Units["NT51917"]);
    }

    /// <summary>An expanded version field can be overridden and reverted through the same binder.</summary>
    [Fact]
    public void VersionInfoFieldOverrideUsesExpandedLocation()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        IcTreeSnapshot baseline = RequireSnapshot(capture.CreateSnapshot([]));
        IcLayout layout = baseline.Units["NT51923"].Facts.Layouts.Values.First(static candidate =>
            candidate.Fields.Any(static field => field.Id == "dpcmi"));
        IcFileSource source = new("overrides/version.yaml", $$"""
            schema-version: 1
            base:
              -
                ic: "NT51923"
                sha256: "{{capture.UnitHashes["NT51923"]}}"
            entries:
              -
                ic: "NT51923"
                layout: "{{layout.Id}}"
                field: "dpcmi"
                property: "at.offset"
                value: "0x15"
                reason: "Exercise an expanded version location."
            """);

        IcTreeSnapshot updated = RequireSnapshot(IcOverrideApplier.Apply(baseline, source));
        IcLocatedField field = Assert.Single(updated.Units["NT51923"].Facts.Layouts[layout.Id].Fields,
            static candidate => candidate.Id == "dpcmi");
        IcEndpoint.Region endpoint = Assert.IsType<IcEndpoint.Region>(Assert.IsType<IcLocator.Range>(field.Resolved.At).Endpoint);
        IcTreeSnapshot restored = RequireSnapshot(IcTreeReloader.Recompute(updated, [new IcUserFileChange(source.Path, null)]));

        Assert.Equal("dpcmi", field.SourceDefinitionId);
        Assert.Equal("dp-input", endpoint.Space);
        Assert.Equal(0x15L, endpoint.Offset);
        Assert.Equal(3L, endpoint.Length);
        Assert.Equal(source.Path, Assert.Single(updated.Units["NT51923"].Overrides).SourcePath);
        Assert.Equivalent(baseline.Units["NT51923"], restored.Units["NT51923"], strict: true);
    }

    /// <summary>An unknown version reference refuses atomically with its original typed source issue.</summary>
    [Fact]
    public void UnknownVersionReferenceReloadKeepsLastGoodSnapshot()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        IcTreeSnapshot baseline = RequireSnapshot(capture.CreateSnapshot([]));
        IcFileSource original = Assert.Single(capture.Sources, static source => source.Path == "ic/nt51923.yaml");
        string changed = original.Text.Replace("dp.initial-code.single", "dp.unknown.single", StringComparison.Ordinal);
        Assert.NotEqual(original.Text, changed);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(baseline, [new IcUserFileChange(original.Path, changed)]);

        Assert.False(result.Succeeded);
        Assert.Same(baseline, result.Snapshot);
        IcChangeIssue issue = Assert.Single(result.Issues);
        Assert.Equal(IcChangeIssueCode.SourceValidation, issue.Code);
        Assert.Equal(IcFileErrorCode.DanglingReference, issue.SourceError?.Code);
        Assert.Equal("dp.unknown.single", issue.Subject);
        Assert.Equal(original.Path, issue.Mark.SourcePath);
        Assert.Empty(result.RecomputedIcPaths);
    }

    /// <summary>A version-format edit reaches its transitive users and cannot publish an unsupported decoder.</summary>
    [Fact]
    public void VersionFormatDefinitionReloadRevalidatesItsUsers()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        IcTreeSnapshot baseline = RequireSnapshot(capture.CreateSnapshot([]));
        IcFileSource original = Assert.Single(capture.Sources, static source => source.Path == "definitions/initial-code-version.yaml");
        Assert.Contains(original.Path, baseline.Dependencies.Closure("ic/nt51923.yaml"));
        Assert.Contains(original.Path, baseline.Dependencies.Uses["definitions/dpcmi.yaml"]);
        string changed = original.Text.Replace("length: 3", "length: 4", StringComparison.Ordinal);
        Assert.NotEqual(original.Text, changed);

        IcTreeUpdateResult result = IcTreeReloader.Recompute(baseline, [new IcUserFileChange(original.Path, changed)]);

        Assert.False(result.Succeeded);
        Assert.Same(baseline, result.Snapshot);
        IcChangeIssue issue = Assert.Single(result.Issues);
        Assert.Equal(IcFileErrorCode.InvalidField, issue.SourceError?.Code);
        Assert.Equal("version-info.format.decoder", issue.Subject);
    }

    private static IcTreeSnapshot RequireSnapshot(IcTreeUpdateResult result)
    {
        Assert.True(result.Succeeded, string.Join(";", result.Issues));
        return Assert.IsType<IcTreeSnapshot>(result.Snapshot);
    }
}

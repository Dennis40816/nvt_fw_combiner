// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Preservation belongs to one accepted binding and never manufactures CRC metadata.</summary>
public sealed partial class IcIntegrityPreservationTests
{
    /// <summary>A shared declaration cannot name a missing binding, stage or input, or change header locations.</summary>
    [Theory]
    [InlineData("nt51919-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", "missing-binding", (int)IcFileErrorCode.DanglingReference)]
    [InlineData("[\"nt51919-fw1x-cascade-combiner\"]", "[\"missing-stage\"]", (int)IcFileErrorCode.InvalidField)]
    [InlineData("sources: [\"reference-base\"]", "sources: [\"missing-input\"]", (int)IcFileErrorCode.InvalidField)]
    [InlineData("start: \"0x7100\"", "start: \"0x7101\"", (int)IcFileErrorCode.InvalidField)]
    public void SharedPreservationRejectsInvalidAuthority(string before, string after, int code)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        IcFileSource[] sources = IcFileTreeLoaderTests.Snapshot();
        IcFileSource source = Assert.Single(sources, static item => item.Path == "ic/nt51929.yaml");
        int start = source.Text.IndexOf("binding-integrity:", StringComparison.Ordinal);
        int end = source.Text.IndexOf("aliases:", start, StringComparison.Ordinal);
        string changed = source.Text[..start] + source.Text[start..end].Replace(before, after, StringComparison.Ordinal) + source.Text[end..];

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(
            [.. sources.Select(item => item == source ? item with { Text = changed } : item)]), (IcFileErrorCode)code);

        Assert.Equal(source.Path, error.SourcePath);
    }

    /// <summary>The loader admits preservation on a binding while its shared layout stays unknown.</summary>
    [Fact]
    public void LoaderKeepsPreservationScopedToRuleLayoutPlan()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts ic = catalog.Ics["ic/nt51926.yaml"];
        IcRuleBinding binding = ic.Bindings["nt51926-standard-merge-gen-flash@nt51926-standard-merge-256k"];
        IcPlanBinding link = Assert.Single(binding.Plans);
        IcLayout raw = ic.Layouts[link.LayoutId];

        IcLayout selected = IcRuleBinder.IntegrityLayout(raw, link);

        Assert.Equal("preserve", Assert.Single(link.Integrity).Kind);
        Assert.Equal("unknown", Assert.Single(raw.Integrity, static item => item.Id == "header-crc").Kind);
        IcIntegrity preserved = Assert.Single(selected.Integrity, static item => item.Id == "header-crc");
        Assert.Equal("preserve", preserved.Kind);
        Assert.Equal(["tp-input"], preserved.Sources);
        Assert.Empty(preserved.ProcessorStages);
        Assert.Equal(Assert.Single(raw.Integrity, static item => item.Id == "header-crc").WriteLocations, preserved.WriteLocations);
    }

    /// <summary>A declaration cannot alter the inherited half-open header locations.</summary>
    [Fact]
    public void BinderRejectsChangedHeaderLocation()
    {
        IcLayout layout = IcMetadataTestFactory.Layout() with
        {
            Integrity = [new IcIntegrity("header-crc", null, "unknown", "Not declared.", [],
                [new IcAddressedRange("output-image", new ByteRange(0, 0x100))])],
        };
        IcPlanBinding link = new("layout", "plan", "name")
        {
            Integrity = [new IcIntegrity("header-crc", null, "preserve", "Preserve input bytes.", [],
                [new IcAddressedRange("output-image", new ByteRange(0, 0xFF))]) { Sources = ["input"] }],
        };

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcRuleBinder.IntegrityLayout(layout, link));

        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
        Assert.Equal("integrity.header-crc", error.Error.Subject);
    }

    /// <summary>A preservation fact creates neither a CRC value nor a verification result.</summary>
    [Fact]
    public void PreservationDoesNotCreateMetadataOrVerifiedCrc()
    {
        IcLayout layout = IcMetadataTestFactory.Layout() with
        {
            Integrity = [new IcIntegrity("header-crc", null, "preserve", "Preserve input bytes.", [], [])],
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
        Assert.Empty(projection.Bindings);
        Assert.Empty(projection.Selections);
        Assert.Empty(projection.FormattedProjections);
        Assert.Empty(projection.Errors);
    }

    /// <summary>Preservation adds no computed or verified value to existing input metadata.</summary>
    [Fact]
    public void PreservationRetainsOnlyPreviouslyDeclaredInputMetadata()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);
        IcLayout original = IcMetadataTestFactory.Layout(field);
        IcMetadataProjection expected = IcMetadataProjector.Project(original);
        IcLayout preserved = original with
        {
            Integrity = [new IcIntegrity("header-crc", null, "preserve", "Preserve input bytes.", [], [])],
        };

        IcMetadataProjection actual = IcMetadataProjector.Project(preserved);

        Assert.Equivalent(expected, actual, strict: true);
    }

}

// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Validates independent group components without publishing metadata structures.</summary>
public sealed class IcMetadataGroupProjectionTests
{
    private const string Definition = """
        definition: "components"
        kind: "group"
        fields:
          -
            kind: "scalar"
            id: "alpha"
            decoder: "dpcmi-version"
            required: false
          -
            kind: "scalar"
            id: "beta"
            decoder: "dpcmi-version"
            required: false
          -
            kind: "scalar"
            id: "gamma"
            decoder: "dpcmi-version"
            required: false
        """;

    private const string Placement = """
        id: "component-set"
        definition: "components"
        required: false
        at:
          kind: "group"
          locations:
            -
              id: "alpha"
              at:
                space: "input"
                start: "0x20"
                end: "0x23"
                within: "image"
            -
              id: "beta"
              at:
                space: "input"
                start: "0x40"
                end: "0x43"
                within: "image"
            -
              id: "gamma"
              at:
                space: "input"
                start: "0x60"
                end: "0x63"
                within: "image"
        """;

    private static string ParentlessPlacement => Placement.Replace("within: \"image\"", string.Empty, StringComparison.Ordinal);

    /// <summary>A group of three arbitrary components validates and emits no consumer metadata.</summary>
    [Fact]
    public void ThreeIndependentComponentsValidateWithoutEmittingStructures()
    {
        IcLocatedField group = Group();

        IcMetadataProjection projection = IcMetadataProjector.Project(Layout(group));

        Assert.Equal(3, group.Resolved.Fields.Length);
        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
        Assert.Empty(projection.Bindings);
        Assert.Empty(projection.Selections);
        Assert.Empty(projection.RequiredStructureIds);
        Assert.Empty(projection.FormattedProjections);
        Assert.Empty(projection.FormatPolicies);
    }

    /// <summary>The last component uses the same scalar decoder admission as a structure field.</summary>
    [Fact]
    public void LastComponentReusesScalarDecoderAdmission()
    {
        IcLocatedField group = Group(definition: LastDecoder("u24le"));

        IcMetadataProjection projection = IcMetadataProjector.Project(Layout(group));

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
    }

    /// <summary>An unknown decoder in the last component is not hidden by earlier valid components.</summary>
    [Fact]
    public void UnknownLastComponentDecoderFailsClosed()
    {
        IcLocatedField group = Group(definition: LastDecoder("unknown"));

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(Layout(group), group), IcFileErrorCode.InvalidField);

        Assert.Equal("decoder", error.Subject);
        Assert.Equal("metadata-test.yaml", error.SourcePath);
    }

    /// <summary>A known scalar decoder still rejects a component whose width disagrees.</summary>
    [Fact]
    public void ComponentDecoderWidthIsNotSkipped()
    {
        IcLocatedField group = Group(definition: LastDecoder("u32le"));

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(Layout(group), group), IcFileErrorCode.InvalidField);

        Assert.Equal("decoder.width", error.Subject);
    }

    /// <summary>The binding owner refuses a missing group definition.</summary>
    [Fact]
    public void UnknownGroupDefinitionFailsBinding()
    {
        string placement = Placement.Replace("definition: \"components\"", "definition: \"missing\"", StringComparison.Ordinal);

        IcBindingException exception = Assert.Throws<IcBindingException>(() => _ = Group(placement));

        Assert.Equal((IcFileErrorCode.DanglingReference, "missing"), (exception.Error.Code, exception.Error.Subject));
    }

    /// <summary>Default strict containment retains the original missing-parent error.</summary>
    [Fact]
    public void StrictComponentWithoutWithinRetainsTypedError()
    {
        IcLocatedField group = Group(ParentlessPlacement);

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(Layout(group), group), IcFileErrorCode.MissingField);

        Assert.Equal("at.within", error.Subject);
    }

    /// <summary>Loose components can exist outside all regions, including exactly at the input end.</summary>
    [Fact]
    public void LooseComponentsAtInputBoundaryNeedNoParentRegion()
    {
        IcLocatedField group = Group(ParentlessPlacement);
        IcLayout layout = Layout(group, 0x63) with { RegionContainment = "loose", Regions = [] };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
    }

    /// <summary>Loose containment does not admit a final component beyond a declared input length.</summary>
    [Fact]
    public void LooseComponentBeyondInputLengthFailsClosed()
    {
        IcLocatedField group = Group(ParentlessPlacement);
        IcLayout layout = Layout(group, 0x62) with { RegionContainment = "loose", Regions = [] };

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(layout, group), IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("at.input-length", error.Subject);
    }

    /// <summary>An upper bound or unknown length cannot prove that every input contains the components.</summary>
    [Theory]
    [InlineData(0x1L, null)]
    [InlineData(0x1L, 0x100L)]
    [InlineData(null, 0x100L)]
    [InlineData(null, null)]
    public void LooseComponentsRejectUnprovenInputCoverage(long? minimumLength, long? maximumLength)
    {
        IcLocatedField group = Group(ParentlessPlacement);
        IcInput input = new("input", "firmware", false, [], minimumLength, maximumLength,
            "reject", null, "reject", 0, 1, []);
        IcLayout layout = Layout(group, input) with { RegionContainment = "loose", Regions = [] };

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(layout, group), IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("at.input-length", error.Subject);
        Assert.Equal("metadata-test.yaml", error.SourcePath);
    }

    /// <summary>A minimum that covers the final half-open range proves coverage without an upper bound.</summary>
    [Theory]
    [InlineData(0x63L)]
    [InlineData(0x100L)]
    public void LooseComponentsAcceptGuaranteedMinimumCoverage(long minimumLength)
    {
        IcLocatedField group = Group(ParentlessPlacement);
        IcInput input = new("input", "firmware", false, [], minimumLength, null,
            "reject", null, "reject", 0, 1, []);
        IcLayout layout = Layout(group, input) with { RegionContainment = "loose", Regions = [] };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
    }

    /// <summary>Every listed exact size contains every component, even when the minimum is listed last.</summary>
    [Fact]
    public void LooseComponentsAcceptAllCoveringExactSizes()
    {
        IcLocatedField group = Group(ParentlessPlacement);
        IcInput input = new("input", "firmware", false, [0x100, 0x63], null, null,
            "reject", null, "reject", 0, 1, []);
        IcLayout layout = Layout(group, input) with { RegionContainment = "loose", Regions = [] };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.True(projection.IsComplete);
        Assert.Empty(projection.Structures);
    }

    /// <summary>One exact size that omits the final byte invalidates the entire group.</summary>
    [Fact]
    public void LooseComponentsRejectOneShortExactSize()
    {
        IcLocatedField group = Group(ParentlessPlacement);
        IcInput input = new("input", "firmware", false, [0x100, 0x62], null, null,
            "reject", null, "reject", 0, 1, []);
        IcLayout layout = Layout(group, input) with { RegionContainment = "loose", Regions = [] };

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(layout, group), IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("at.input-length", error.Subject);
    }

    /// <summary>A named but undeclared input space cannot become an unrestricted loose component.</summary>
    [Fact]
    public void LooseComponentRequiresDeclaredInputSpace()
    {
        IcLocatedField group = Group(ParentlessPlacement.Replace("space: \"input\"", "space: \"missing\"", StringComparison.Ordinal));
        IcLayout layout = Layout(group) with { RegionContainment = "loose", Regions = [] };

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(layout, group), IcFileErrorCode.DanglingReference);

        Assert.Equal("at.space", error.Subject);
    }

    /// <summary>A loose declaration still honors an explicitly named region.</summary>
    [Fact]
    public void LooseComponentCannotIgnoreAnExplicitParent()
    {
        IcLocatedField group = Group(Placement.Replace("within: \"image\"", "within: \"missing\"", StringComparison.Ordinal));
        IcLayout layout = Layout(group) with { RegionContainment = "loose" };

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(layout, group), IcFileErrorCode.DanglingReference);

        Assert.Equal("missing", error.Subject);
    }

    /// <summary>Empty half-open ranges retain the range parser's typed error.</summary>
    [Fact]
    public void EmptyComponentRangeFailsBinding()
    {
        string placement = Placement.Replace("end: \"0x63\"", "end: \"0x60\"", StringComparison.Ordinal);

        IcBindingException exception = Assert.Throws<IcBindingException>(() => _ = Group(placement));

        Assert.Equal(IcFileErrorCode.EmptyRange, exception.Error.Code);
    }

    /// <summary>The IC schema rejects an unknown containment policy before projection.</summary>
    [Fact]
    public void UnknownRegionContainmentFailsSchemaAdmission()
    {
        (IcFileSource[] sources, string path) = SourcesWithContainment("unknown");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("$.region-containment", error.Subject);
        Assert.Equal(path, error.SourcePath);
    }

    /// <summary>Each accepted IC policy reaches every layout without a separate per-layout option.</summary>
    [Theory]
    [InlineData("strict")]
    [InlineData("loose")]
    public void DeclaredRegionContainmentReachesLayouts(string containment)
    {
        (IcFileSource[] sources, string path) = SourcesWithContainment(containment);

        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));

        Assert.All(catalog.Ics[path].Layouts.Values, layout => Assert.Equal(containment, layout.RegionContainment));
    }

    private static IcLocatedField Group(string placement = Placement, string definition = Definition)
    {
        Dictionary<string, YamlMapping> definitions = new(StringComparer.Ordinal)
        {
            ["components"] = IcMetadataTestFactory.Parse(definition),
        };
        return IcMetadataBinding.Locate(IcMetadataTestFactory.Parse(placement), definitions);
    }

    private static IcLayout Layout(IcLocatedField group, long length = 0x100)
    {
        IcInput input = new("input", "firmware", false, [length], null, null, "reject", null, "reject", 0, 1, []);
        return Layout(group, input);
    }

    private static IcLayout Layout(IcLocatedField group, IcInput input)
    {
        return IcMetadataTestFactory.Layout(group) with
        {
            Inputs = ImmutableDictionary<string, IcInput>.Empty.Add(input.Id, input),
        };
    }

    private static string LastDecoder(string decoder)
    {
        const string declaration = "decoder: \"dpcmi-version\"";
        int start = Definition.LastIndexOf(declaration, StringComparison.Ordinal);
        return Definition.Remove(start, declaration.Length).Insert(start, $"decoder: \"{decoder}\"");
    }

    private static (IcFileSource[] Sources, string Path) SourcesWithContainment(string containment)
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.Snapshot();
        IcFileSource document = sources.First(static source => source.Path.StartsWith("ic/", StringComparison.Ordinal) &&
            !source.Text.Contains("region-containment:", StringComparison.Ordinal));
        string changed = document.Text.Replace("schema-version: 1", $"schema-version: 1\nregion-containment: \"{containment}\"", StringComparison.Ordinal);
        return ([.. sources.Select(source => source.Path == document.Path ? source with { Text = changed } : source)], document.Path);
    }
}

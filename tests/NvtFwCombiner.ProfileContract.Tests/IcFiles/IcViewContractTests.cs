// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Admits explicit input, access, bank geometry and read-only inspection declarations.</summary>
public sealed class IcViewContractTests
{
    /// <summary>The physical map names the root region that exceeds its declared flash capacity.</summary>
    [Fact]
    public void OversizedPhysicalMapReportsTheRegionAndCapacity()
    {
        const string root = """
            physical-maps:
              -
                id: "nt51919-ab-merge-512k-ab-merge-ic-count1"
                regions:
                  -
                    id: "ab-image"
                    space: "flash"
                    start: "0x0"
                    end: "0x80000"
            """;
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51929.yaml", root,
            root.Replace("0x80000", "0x100000", StringComparison.Ordinal));

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("physical-map", error.Subject);
        Assert.Equal("Firmware region 'ab-image' exceeds the map capacity. (Parameter 'regions')", error.RelatedSubject);
    }

    /// <summary>The selection maximum cannot exceed the number of optional inputs in its group.</summary>
    [Fact]
    public void SelectionMaximumReportsTheGroupBounds()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("rules/ab-merge.nt51929.yaml", "max: 1", "max: 2");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("contracts", error.Subject);
        Assert.Equal("Selection bounds must satisfy 0 <= minimum <= maximum <= member count. (Parameter 'maximumSelected')",
            error.RelatedSubject);
    }

    /// <summary>Input roles and extensions remain explicit profile-owned values.</summary>
    [Fact]
    public void InputsRetainTheirDeclaredRolesAndExtensions()
    {
        IcViewContract contract = Catalog().Rules["standard-merge"].Contracts["nt51917-standard-merge-gen-flash-alias"];

        CompositionInputSlotDefinition input = Assert.Single(contract.Inputs, static input => input.SlotId == "tp-input");

        Assert.Equal("tp", input.Role);
        Assert.Equal([".bin"], input.AcceptedExtensions);
        Assert.Equal(CompiledInputArtifactClass.TpFirmware, input.ArtifactClass);
    }

    /// <summary>Access includes the exact human-readable reason independently of the operation graph.</summary>
    [Fact]
    public void AccessRetainsKindAndProfileReason()
    {
        IcViewContract contract = Catalog().Rules["standard-merge"].Contracts["nt51917-standard-merge-gen-flash-alias"];

        IcAccessRequirement access = Assert.Single(contract.Access, static access => access.RegionId == "tp-code");

        Assert.Equal(RegionAccessKind.Whole, access.Access);
        Assert.Equal("Owner-confirmed NT51917 perfect-family member uses the canonical NT51927 Standard Merge TP range.", access.Reason);
        Assert.Empty(access.AllowedRegions);
    }

    /// <summary>Logical view identity and its named address space survive declaration loading.</summary>
    [Fact]
    public void LogicalViewRetainsItsIdentityAndRegion()
    {
        IcViewContract contract = Catalog().Rules["standard-merge"].Contracts["nt51917-standard-merge-gen-flash-alias"];

        IcPhysicalView view = Assert.Single(contract.Views, static view => view.Id == "tp-output");

        Assert.Equal("output-image", view.Space);
        Assert.Equal("tp-code", Assert.IsType<IcEndpoint.Region>(view.Range).RegionId);
    }

    /// <summary>Parts access retains an explicit list of direct canonical children.</summary>
    [Fact]
    public void PartsAccessRetainsAllowedSubregions()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("rules/standard-merge.yaml",
            "region: \"tp-code\"\n        access: \"whole\"",
            "region: \"flash-image\"\n        access: \"parts\"\n        allowed-regions: [\"tp-code\"]");

        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));

        IcAccessRequirement access = catalog.Rules["standard-merge"].Contracts["nt51917-standard-merge-gen-flash-alias"].Access[0];
        Assert.Equal(RegionAccessKind.Parts, access.Access);
        Assert.Equal(["tp-code"], access.AllowedRegions);
    }

    /// <summary>Bank geometry retains physical parents rather than authoring facets.</summary>
    [Fact]
    public void BankPhysicalGeometryRetainsTheCanonicalParentAndConstraint()
    {
        IcLayout layout = Catalog().Ics["ic/nt51929.yaml"].Layouts["nt51929-ab-merge-512k-ab-merge-ic-count1"];

        IcRegion region = Assert.Single(layout.PhysicalRegions, static region => region.Id == "tpa-code");

        Assert.Equal("a-bank", region.Parent);
        Assert.Equal("whole", region.Access);
        Assert.Equal("tp", region.Owner);
        Assert.Equal(1L, region.Alignment);
    }

    /// <summary>An explicitly empty full-image metadata view remains read-only and identifiable.</summary>
    [Fact]
    public void FullImageViewRetainsTheDeliberateNoMetadataCase()
    {
        IcReadView view = Catalog().Ics["ic/nt51928.yaml"].ReadViews["nt51928-standard-merge-256k-full-image-metadata"];

        Assert.Equal("nt51928-standard-merge-256k", view.MapId);
        Assert.Equal(RegionAccessKind.ReadOnly, view.Access);
        Assert.Equal(["NT51928"], view.Members);
        Assert.Empty(view.MetadataBindings);
        Assert.NotEmpty(view.EvidenceRefs);
    }

    /// <summary>Metadata-bearing read views retain canonical structure and exact target references.</summary>
    [Fact]
    public void FullImageViewRetainsDeclaredMetadataBindings()
    {
        IcReadView view = Catalog().Ics["ic/nt51929.yaml"].ReadViews[
            "nt51919-nt51929-nt51932-perfect-map-256k-full-image-metadata"];

        IcReadMetadataBinding binding = Assert.Single(view.MetadataBindings);

        Assert.Equal("dpcmi-inspection", binding.Id);
        Assert.Equal("dpcmi", binding.StructureId);
        Assert.Equal(4, binding.Targets.Length);
        Assert.NotEmpty(binding.EvidenceRefs);
    }

    /// <summary>Gets malformed values for each added declaration category.</summary>
    public static TheoryData<string, string, string, string> InvalidFacts => new()
    {
        { "rules/standard-merge.yaml", "accepted-extensions:", "acceptedExtensions:", nameof(IcFileErrorCode.MissingField) },
        { "rules/customized-merge.yaml", "minimum-bytes: \"0x1\"", "minimum-bytes: 1", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "accepted-extensions: [\".bin\"]", "accepted-extensions: [\"\"]", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "accepted-extensions: [\".bin\"]", "accepted-extensions: [\".bin\", \".bin\"]", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "role: \"tp\"", "role: \"\"", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "access: \"whole\"", "access: \"unknown\"", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "access: \"whole\"", "access: \"parts\"\n        allowed-regions: [\"unknown-region\"]", nameof(IcFileErrorCode.DanglingReference) },
        { "rules/standard-merge.yaml", "access: \"whole\"", "access: \"parts\"", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "reason: \"Owner-confirmed NT51917 perfect-family member uses the canonical NT51927 Standard Merge TP range.\"", "reason: \"\"", nameof(IcFileErrorCode.InvalidField) },
        { "rules/standard-merge.yaml", "region: \"tp-code\"", "region: \"unknown-region\"", nameof(IcFileErrorCode.DanglingReference) },
        { "rules/standard-merge.yaml", "id: \"tp-output\"", "id: \"tp-source\"", nameof(IcFileErrorCode.DuplicateId) },
        { "ic/nt51928.yaml", "read-view: \"nt51928-standard-merge-256k-full-image-metadata\"", "read-view: \"unknown-view\"", nameof(IcFileErrorCode.DanglingReference) },
        { "ic/nt51928.yaml", "metadata: \"none\"", "metadata: \"unknown\"", nameof(IcFileErrorCode.InvalidField) },
        { "ic/nt51928.yaml", "metadata: \"none\"", "metadata: []", nameof(IcFileErrorCode.InvalidField) },
        { "ic/nt51928.yaml", "access: \"read-only\"", "access: \"whole\"", nameof(IcFileErrorCode.InvalidField) },
        { "ic/nt51929.yaml", "physical-map: \"nt51919-ab-merge-512k-ab-merge-ic-count1\"", "physical-map: \"unknown-map\"", nameof(IcFileErrorCode.DanglingReference) },
    };

    /// <summary>Bad values fail with located typed reasons before projection.</summary>
    [Theory]
    [MemberData(nameof(InvalidFacts))]
    public void MalformedFactIsRejected(string path, string before, string after, string code)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce(path, before, after);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), Enum.Parse<IcFileErrorCode>(code));

        Assert.True(error.Mark.Line > 0);
    }

    private static IcRuleCatalog Catalog()
    {
        return IcRuleBankTestSupport.Catalog();
    }
}

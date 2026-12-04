// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves every V2 issue through both General Merge source entry points.</summary>
public sealed partial class BuiltInFirmwareSourceTests
{
    /// <summary>Multiple invalid mappings keep their public issue values, order and count.</summary>
    [Fact]
    public void GeneralMergeRetainsAllV2CompilationIssues()
    {
        BuiltInGeneralMergeContractRequest original = BuiltInFirmwareSourceFixture.Request("NT51926");
        BuiltInGeneralMergeContractRequest request = original with
        {
            Initializer = new GeneralMergeOutputInitializer(1),
            Mappings = [original.Mappings[0], new ExplicitMapping("second", 2, ExplicitMappingOperationKind.CopyRange,
                "source-1", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage, new ByteRange(2, 2),
                OverlapPolicy.Reject, 1, "Synthetic second out-of-bounds mapping")],
        };

        BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> expectedContracts = fixture.V2.ReadGeneralMergeContracts(request);
        BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> actualContracts = fixture.Ic.ReadGeneralMergeContracts(request);
        BuiltInFirmwareSourceResult<CompiledComposition> expectedCompilation = fixture.V2.CompileLogicalOutput(request);
        BuiltInFirmwareSourceResult<CompiledComposition> actualCompilation = fixture.Ic.CompileLogicalOutput(request);

        Assert.True(expectedContracts.GetIssues().Length > 1);
        Assert.True(expectedCompilation.GetIssues().Length > 1);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedContracts.GetIssues(), actualContracts.GetIssues(), "contracts.issues"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedCompilation.GetIssues(), actualCompilation.GetIssues(), "compilation.issues"));
    }
}

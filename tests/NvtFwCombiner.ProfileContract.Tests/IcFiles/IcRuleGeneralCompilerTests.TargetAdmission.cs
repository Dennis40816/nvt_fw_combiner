// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Retains General Replace target admission that runtime CtrlRAM admission precedes.</summary>
public sealed partial class IcRuleGeneralCompilerTests
{
    /// <summary>An output target past capacity still reaches the IC policy-root range guard in General Replace.</summary>
    [Fact]
    public void GeneralReplaceTargetRangeBeyondOutputFailsMappingAdmission()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Replace();
        ExplicitMapping mapping = Mapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(4, 2));

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            ReplaceRequest(mapping)), IcFileErrorCode.InvalidField);

        Assert.Equal(mapping.MappingId, error.Subject);
    }

    /// <summary>A protected child remains unwritable under an otherwise writable General Replace parent.</summary>
    [Fact]
    public void GeneralReplaceCannotWriteProtectedChild()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = ReplaceWithProtectedChild();
        ExplicitMapping mapping = new("protected-child", 0, ExplicitMappingOperationKind.ReplaceRange, "source-1",
            new ByteRange(0, 1), CompositionAddressSpaceIds.OutputImage, new ByteRange(1, 1),
            OverlapPolicy.Reject, 1, "Protected child refusal.");

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            ReplaceRequest(mapping)), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.plan.region-access-denied", error.Subject);
    }
}

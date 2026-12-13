// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunRequest
{
    /// <summary>Projects the IC compiler's admitted footer compilation while retaining the exact input and naming publication.</summary>
    public CompositionRunRequest WithVendorFooterCompilation(CompiledComposition composition)
    {
        ArgumentNullException.ThrowIfNull(composition);
        ResolvedCapability? capability = ResolvedCapability is { } current
            ? new ResolvedCapability(current.Identity, current.CapabilityFingerprint, composition, current.Authoring,
                current.Publication, current.Evidence, current.MetadataPlan, current.ResolutionToken,
                current.CompilationContract, current.RuntimeReferenceProof, current.MemoryLayoutContext) : null;
        composition = capability?.CompiledComposition ?? composition;
        AcceptedOutputNamingInspection? inspection = OutputNamingInspection is { } accepted
            ? new AcceptedOutputNamingInspection(accepted.RouteId, composition.CompilationFingerprint, accepted.Plan, accepted.Snapshot) : null;
        OutputNamingAdmissionIdentity? naming = OutputNamingAdmission is { } admission
            ? new OutputNamingAdmissionIdentity(admission.RouteId, composition.CompilationFingerprint,
                admission.ResolutionToken, admission.AuthoringRevision) : null;
        return new CompositionRunRequest(RunId, composition, ArtifactBindings.Values,
            OutputFileName, IcNumberSelection, IsOutputFileNameOverride, AbMergeTopologySelection,
            AdvisoryIssues, GeneralAdmission, inspection, naming, capability)
        {
            PreparedOutputName = PreparedOutputName,
            BundleDelivery = BundleDelivery,
            IssueSnapshotIdentity = IssueSnapshotIdentity,
            NamingInstant = NamingInstant,
        };
    }
}

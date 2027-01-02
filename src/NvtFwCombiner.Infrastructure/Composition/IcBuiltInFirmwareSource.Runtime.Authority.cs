// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<IcRuntimePlanAuthority> ReadRuntimeAuthority(CapabilityRouteIdentity identity)
    {
        BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = ReadDynamicRoute(identity);
        if (publication is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Refused(refused.Refusal);
        }
        CanonicalCapabilityPolicyRoute policy = Publication.FindPolicy(identity)!;
        try
        {
            return CreateRuntimeAuthority(publication.Require().VerifyDefinitionPin(policy));
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
        {
            BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Refused failure =
                IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcRuntimePlanAuthority>(CapabilityCatalogIssueCodes.SourceInvalid);
            return new BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Refused(failure.Refusal with
            {
                CompilationIssues = [new CompositionIssue(CapabilityCatalogIssueCodes.SourceInvalid, exception.Message)],
            });
        }
    }

    private static BuiltInFirmwareSourceResult<IcRuntimePlanAuthority> CreateRuntimeAuthority(
        CanonicalDynamicRoute.VerifiedDefinition verified)
    {
        CanonicalDynamicCapabilityDefinition definition = verified.Definition;
        CanonicalCapabilityCompilationContract contract = definition.CompilationContract;
        IcRuntimePlanKind? kind = contract.CompilerSemanticId switch
        {
            CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId => IcRuntimePlanKind.Logical,
            CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId => IcRuntimePlanKind.Reference,
            CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId => IcRuntimePlanKind.Bank,
            _ => null,
        };
        bool declared = kind == IcRuntimePlanKind.Logical
            ? definition.Identity.WorkflowId == ExperienceIds.GeneralMerge
            : definition.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && contract.IcSourceTree is { } runtimeTree &&
                contract.SemanticBindingIds.Contains(CanonicalCapabilityCompilationContract.RuntimeSourceTreeBinding(runtimeTree), StringComparer.Ordinal);
        return !declared || kind is null || contract.IcSourceTree is not { } tree
            ? IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcRuntimePlanAuthority>(new IcFileError(
                IcFileErrorCode.RuntimeSpecializationNotDeclared, new SourceMark(1, 1), ProfileCompilationIssueCodes.RuntimeSpecializationNotDeclared))
            : new BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Available(
                new IcRuntimePlanAuthority(kind.Value, tree.TreeDigest, definition.Identity.RouteId));
    }
}

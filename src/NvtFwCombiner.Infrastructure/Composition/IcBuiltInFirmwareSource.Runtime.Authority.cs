// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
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
        CanonicalCapabilityPolicyRoute policy = _policy.Value.Routes.First(route => route.Identity == identity);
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
            CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId => IcRuntimePlanKind.Reference,
            CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId => IcRuntimePlanKind.Bank,
            _ => null,
        };
        return definition.Identity.WorkflowId != ExperienceIds.CtrlRamReplace || kind is null || contract.IcSourceTree is not { } tree ||
            !contract.SemanticBindingIds.Contains(CanonicalCapabilityCompilationContract.RuntimeSourceTreeBinding(tree), StringComparer.Ordinal)
            ? IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcRuntimePlanAuthority>(new IcFileError(
                IcFileErrorCode.RuntimeSpecializationNotDeclared, new SourceMark(1, 1), "profile.ic.runtime-specialization.not-declared"))
            : new BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Available(
                new IcRuntimePlanAuthority(kind.Value, tree.TreeDigest, definition.Identity.RouteId));
    }
}

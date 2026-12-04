// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Ratchets named V2 read points until the IC source owns their remaining facts.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    private const string CompositionPath = "NvtFwCombiner.Infrastructure/Composition/";

    // V2 reads are frozen at 31f4dbaa26a03d96b8be52fdd6d8baf1efc20926, including previously invisible reads.
    // Delete entries and lower counts as reads migrate; never add or raise them.
    private static readonly (string File, string Member, string Read, int Count, string Fact)[] RemainingV2Reads =
    [
        ("BuiltInCanonicalMetadataDefinitionResolver.cs", "TryResolve", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "Exact V2 metadata provider bundle and definition."),
        ("BuiltInCanonicalMetadataDefinitionResolver.cs", "TryResolve", "BuiltInV2BundleRegistry.All", 1,
            "Exact V2 metadata provider bundle and definition."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ValidateAbReference", "CanonicalDynamicRouteInventory.FindBankReplaceBinding", 2,
            "V2 AB layout, local profile-entry hash and native-count authority."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ValidateAbReference", "BuiltInV2BundleRegistry.All", 2,
            "V2 AB layout, local profile-entry hash and native-count authority."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "HasTrustedPartialAbStructure", "CanonicalDynamicRouteInventory.FindBankReplaceBinding", 1,
            "V2 Partial AB branch association and local map."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "HasTrustedPartialAbStructure", "BuiltInV2BundleRegistry.All", 1,
            "V2 Partial AB branch association and local map."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ResolveAbReferenceRoute", "CanonicalDynamicRouteInventory.FindBankReplaceBinding", 2,
            "V2 AB route association for the selected native count."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ResolveAb", "CanonicalDynamicRouteInventory.FindBankReplaceBinding", 1,
            "V2 AB layout and local compilation authorities."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ResolveAb", "BuiltInV2BundleRegistry.All", 2,
            "V2 AB layout and local compilation authorities."),
        ("BuiltInCtrlRamAuthoringAdapter.FirmwareVersion.cs", "TryCreateCtrlRamFirmwareVersionWritePlan", "postbuildProfile.FirmwareConfigWriteRoute", 2,
            "V2 firmware-version edit propagation route."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "TryResolveCtrlRamCapability", "CtrlRamV2RouteRegistry.TryResolve", 1,
            "V2 CtrlRAM route identity before runtime compilation."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "TryResolveCtrlRamCapability", "CanonicalDynamicRouteInventory.ResolveCtrlRamIdentity", 1,
            "V2 CtrlRAM route identity before runtime compilation."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "CompileCtrlRamV2", "BuiltInV2BundleRegistry.All", 1,
            "V2 runtime reference profile and compiler."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "CreateCompileRequest", "CanonicalDynamicRouteInventory.TryResolveCtrlRamEnvelopeTemplate", 1,
            "V2 source envelope and firmware-version edit request."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "CreateCompileRequest", "BuiltInV2BundleRegistry.All", 1,
            "V2 source envelope and firmware-version edit request."),
        ("BuiltInFirmwareInspection.Metadata.cs", "TryResolveNumberTokenForFirmwareConfig", "CtrlRamV2RouteRegistry.TryResolve", 1,
            "V2 CtrlRAM branch association for number suggestion."),
        ("BuiltInGeneralAuthoringPlanner.cs", "CanPlanGeneralReplace", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 General Replace route availability."),
        ("BuiltInGeneralAuthoringPlanner.cs", "GetGeneralMergeAdmission", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", 1,
            "V2 General Merge admission parent profile."),
        ("BuiltInGeneralAuthoringPlanner.cs", "GetGeneralReplaceAdmission", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 current Saved Rule parent, earlier parents and admission authority."),
        ("BuiltInGeneralAuthoringPlanner.cs", "GetGeneralReplaceAdmission", "registration.ExactParent.Admission", 3,
            "V2 current Saved Rule parent, earlier parents and admission authority."),
        ("BuiltInGeneralAuthoringPlanner.cs", "PlanGeneralMerge", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", 1,
            "V2 General Merge registration and current parent authority."),
        ("BuiltInGeneralAuthoringPlanner.cs", "PlanGeneralReplace", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 General Replace admission and runtime authority."),
        ("BuiltInGeneralAuthoringPlanner.cs", "PlanGeneralReplace", "registration.ExactParent.Admission", 3,
            "V2 General Replace admission and runtime authority."),
        ("BuiltInGeneralAuthoringPlanner.cs", "PlanGeneralReplace", "registration.ExactParent.Runtime", 1,
            "V2 General Replace admission and runtime authority."),
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "PlanGeneralMergeDraft", "registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext", 1,
            "V2 Saved Rule current parent, profile-entry hash and logical compiler."),
        ("BuiltInGeneralAuthoringPlanner.GeneralReplace.Readiness.cs", "TryResolveGeneralReplaceCompiledRoute", "registration.Compile", 1,
            "V2 General Replace compiled profile and metadata identity."),
        ("BuiltInGeneralAuthoringPlanner.GeneralReplace.Readiness.cs", "TryResolveGeneralReplaceCompiledRoute", "registration.CreateMetadataPlan", 1,
            "V2 General Replace compiled profile and metadata identity."),
        ("BuiltInGeneralAuthoringPlanner.GeneralReplace.Readiness.cs", "TryResolveGeneralReplaceRoute", "registration.GetMapVariants", 1,
            "V2 General Replace map variants."),
        ("BuiltInSavedRuleAuthoring.cs", "LoadGeneralMergeSavedRule", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", 1,
            "V2 Saved Rule current parent, profile-entry hash and input policy."),
        ("BuiltInSavedRuleAuthoring.cs", "LoadGeneralMergeSavedRule", "registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext", 1,
            "V2 Saved Rule current parent, profile-entry hash and input policy."),
        ("BuiltInSavedRuleAuthoring.cs", "GetGeneralReplaceSavedRuleReferenceSlotId", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 Saved Rule reference input slot."),
        ("BuiltInSavedRuleAuthoring.cs", "LoadGeneralReplaceSavedRule", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 Saved Rule current parent and ADR 0091 earlier parents."),
        ("BuiltInSavedRuleAuthoring.cs", "LoadGeneralReplaceSavedRule", "registration.SavedRuleAdmissionContext", 1,
            "V2 Saved Rule current parent and ADR 0091 earlier parents."),
        ("BuiltInV2BundlePreload.cs", "Run", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 preload trust index and installed bundles."),
        ("BuiltInV2BundlePreload.cs", "Run", "BuiltInV2BundleRegistry.All", 1,
            "V2 preload trust index and installed bundles."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "BuiltInV2DynamicCompilationAdapter", "BuiltInV2RegistrationRegistry.FindAbMergeRegistration", 1,
            "V2 AB registration lookup delegate."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "GetMapSelectionPrerequisite", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 Standard Merge selection prerequisite."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "GetDeclaredMapMetadataPlan", "registration.GetMapVariants", 1,
            "V2 declared map metadata."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "TryGetSourceEnvelopeMapVariant", "registration.GetMapVariants", 1,
            "V2 source envelope map."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "Compile", "BuiltInV2RegistrationRegistry.FindAbMergeRegistration", 1,
            "V2 AB compilation registration."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "CompileRegistration", "registration.CreateMetadataPlan", 1,
            "V2 compiled metadata plan."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "ResolveRegistration", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 map-bound compilation registration."),
        ("BuiltInV2RegistrationRegistry.cs", "GeneralMergeByIc", "BuiltInV2BundleRegistry.All", 1,
            "V2 General Merge bundle registrations."),
        ("BuiltInV2RegistrationRegistry.cs", "GeneralReplaceByIc", "BuiltInV2BundleRegistry.All", 1,
            "V2 General Replace bundle registrations."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateRegistrations", "BuiltInV2BundleRegistry.All", 1,
            "V2 package trust index and registered bundles."),
        ("BuiltInV2RegistrationRegistry.cs", "SelectRegistrations", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 package trust index and registered bundles."),
        ("CanonicalCapabilityDisclosureInventory.cs", "Create", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 family disclosure membership and registered profiles."),
        ("CanonicalCapabilityDisclosureInventory.cs", "ResolveDisclosureFamilies", "BuiltInV2BundleRegistry.All", 1,
            "V2 declared disclosure families."),
        ("CanonicalCapabilityDisclosureInventory.cs", "Create", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 3,
            "V2 family disclosure membership and registered profiles."),
        ("CanonicalCapabilityDisclosureInventory.cs", "Create", "BuiltInV2RegistrationRegistry.AbMerge", 1,
            "V2 family disclosure membership and registered profiles."),
        ("CanonicalCapabilityDisclosureInventory.cs", "CreateFamilySummary", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 Standard Merge family and selection prerequisites."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.GetMapVariants", 1,
            "V2 map, bundle identity and metadata plan."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.BundleContentHash", 1,
            "V2 map, bundle identity and metadata plan."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.CreateMetadataPlan", 1,
            "V2 map, bundle identity and metadata plan."),
        ("CanonicalCompiledRouteInventory.cs", "ResolveRegistration", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 map-bound compilation registration."),
        ("CanonicalCompiledRouteInventory.cs", "ResolveRegistration", "BuiltInV2RegistrationRegistry.FindUniqueAbMergeRegistration", 1,
            "V2 map-bound compilation registration."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "FindBankReplaceBinding", "CtrlRamV2RouteRegistry.All", 2,
            "V2 CtrlRAM definitions for AB branch association."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "BuiltInV2BundleRegistry.All", 2,
            "V2 AB and local bundle identities and bank authority."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "BuiltInV2RegistrationRegistry.AbMerge", 1,
            "V2 AB and local bundle identities and bank authority."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "registration.BundleContentHash", 1,
            "V2 AB and local bundle identities and bank authority."),
        ("CanonicalDynamicRouteInventory.cs", "CreateResolver", "CtrlRamV2RouteRegistry.All", 1,
            "V2 CtrlRAM dynamic definitions."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSourceEnvelope", "registration.GetMapVariants", 1,
            "V2 source envelope maps and bundle identity."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSourceEnvelope", "registration.BundleContentHash", 1,
            "V2 source envelope maps and bundle identity."),
        ("CanonicalDynamicRouteInventory.cs", "TryResolveCtrlRamEnvelopeTemplate", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 Standard counterpart for CtrlRAM source envelope."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveCtrlRamIdentity", "BuiltInV2BundleRegistry.All", 1,
            "V2 CtrlRAM branch and template identity."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSelectionGroup", "registration.GetMapVariants", 1,
            "V2 selected-input map and bundle identity."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSelectionGroup", "registration.BundleContentHash", 1,
            "V2 selected-input map and bundle identity."),
        ("CanonicalDynamicRouteInventory.cs", "FindMapBoundRegistration", "BuiltInV2RegistrationRegistry.FindAbMergeRegistration", 1,
            "V2 map-bound Standard or AB registration."),
        ("CanonicalDynamicRouteInventory.cs", "FindMapBoundRegistration", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 map-bound Standard or AB registration."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralMerge", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", 1,
            "V2 General Merge publication identity."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralMerge", "registration.Bundle.ContentHash", 1,
            "V2 General Merge publication identity."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralReplace", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 General Replace publication identity and map."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralReplace", "registration.GetMapVariants", 1,
            "V2 General Replace publication identity and map."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralReplace", "registration.BundleContentHash", 1,
            "V2 General Replace publication identity and map."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveCtrlRam", "BuiltInV2BundleRegistry.All", 1,
            "V2 CtrlRAM compiler and publication identity."),
        ("CanonicalDynamicRouteInventory.cs", "CreateCtrlRamDefinitions", "BuiltInV2BundleRegistry.All", 1,
            "V2 CtrlRAM map and bundle definition."),
        ("CanonicalFullImageMetadataInventory.cs", "Create", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 full-image metadata inventory."),
        ("CanonicalFullImageMetadataInventory.cs", "CreatePlans", "BuiltInV2BundleRegistry.All", 1,
            "V2 full-image metadata eligibility and definitions."),
        ("CtrlRamV2RouteRegistry.cs", "ResolveBaseNvtEndFlag", "BuiltInV2BundleRegistry.All", 1,
            "V2 Base metadata and end-flag branch facts."),
        ("CtrlRamV2RouteRegistry.cs", "CreateRoutes", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 package trust index and CtrlRAM routes."),
        ("CtrlRamV2RouteRegistry.cs", "CreateRoute", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 Standard counterpart registration."),
        ("SavedRuleV2Inspector.cs", "InspectGeneralMerge", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", 1,
            "V2 Saved Rule current parent, profile-entry hash and input policy."),
        ("SavedRuleV2Inspector.cs", "InspectGeneralMerge", "registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext", 1,
            "V2 Saved Rule current parent, profile-entry hash and input policy."),
        ("SavedRuleV2Inspector.cs", "InspectGeneralReplace", "BuiltInV2RegistrationRegistry.GeneralReplaceByIc", 1,
            "V2 Saved Rule current parent and ADR 0091 earlier parents."),
        ("SavedRuleV2Inspector.cs", "InspectGeneralReplace", "registration.SavedRuleAdmissionContext", 1,
            "V2 Saved Rule current parent and ADR 0091 earlier parents."),
        ("V2BuiltInFirmwareSource.cs", "CreateCatalogBindings", "CanonicalDynamicRouteInventory.IsDynamic", 1,
            "V2 catalog, dynamic route and metadata delegates."),
        ("V2BuiltInFirmwareSource.cs", "CreateCatalogBindings", "CanonicalCompiledRouteInventory.Resolve", 1,
            "V2 catalog, dynamic route and metadata delegates."),
        ("V2BuiltInFirmwareSource.cs", "CreateCatalogBindings", "CanonicalDynamicRouteInventory.CreateResolver", 1,
            "V2 catalog, dynamic route and metadata delegates."),
        ("V2BuiltInFirmwareSource.cs", "CreateCatalogBindings", "CanonicalCapabilityDisclosureInventory.Create", 1,
            "V2 catalog, dynamic route and metadata delegates."),
        ("V2BuiltInFirmwareSource.cs", "CreateCatalogBindings", "CanonicalFullImageMetadataInventory.Create", 1,
            "V2 catalog, dynamic route and metadata delegates."),
        ("V2BuiltInFirmwareSource.cs", "LoadConfigurationFamily", "BuiltInV2RegistrationRegistry.FindAbMergeRegistration", 1,
            "V2 Event Buffer configuration family."),
        ("V2BuiltInFirmwareSource.cs", "ReadGeneralMergeContracts", "BuiltInV2RegistrationRegistry.GeneralMergeByIc", 1,
            "V2 logical output compiler and General Merge contracts."),
        ("V2BuiltInFirmwareSource.cs", "ReadGeneralMergeContracts", "registration.Bundle.CompileLogicalOutput", 1,
            "V2 logical output compiler and General Merge contracts."),
        ("V2BuiltInFirmwareSource.Metadata.cs", "CreateCapabilityDisclosure", "CanonicalCapabilityDisclosureInventory.Create", 1,
            "V2 disclosure inventory."),
        ("V2BuiltInFirmwareSource.Metadata.cs", "CreateFullImageMetadataPlans", "CanonicalFullImageMetadataInventory.Create", 1,
            "V2 full-image metadata inventory."),
        ("V2BuiltInFirmwareSource.Tools.cs", "ReadCtrlRamBaseNvtEndFlag", "CtrlRamV2RouteRegistry.ResolveBaseNvtEndFlag", 1,
            "V2 Base end-flag facts."),
        ("V2BuiltInFirmwareSource.Tools.cs", "ReadCtrlRamRoute", "CtrlRamV2RouteRegistry.All", 1,
            "V2 CtrlRAM postbuild branch."),
        ("../Bundles/AcceptedPrebuiltProfileCatalog.cs", "TryAccept", "ProfileBundleLoader.AdmitManifest", 1, "Retained V2 data owner access."),
        ("../FlashMaps/BuiltInTpFlashMapCatalog.Selection.cs", "Catalog", "BuiltInTpFlashMapCatalog.GetRegions", 1, "Retained V2 data owner access."),
        ("../FlashMaps/BuiltInTpFlashMapCatalog.Selection.cs", "Catalog", "BuiltInTpFlashMapCatalog.GetRegionsForPlan", 1, "Retained V2 data owner access."),
        ("BuiltInCommonFwSelector.cs", "FindTpFlashMap", "BuiltInTpFlashMapCatalog.ShippedCatalog", 1, "Retained V2 data owner access."),
        ("BuiltInCommonFwSelector.cs", "MustRefuseWithoutTpRegions", "BuiltInTpFlashMapCatalog.IcIds", 1, "Retained V2 data owner access."),
        ("BuiltInCommonFwSelector.cs", "TrySelect", "BuiltInPostbuildProfileCatalog.GetProfiles", 1, "Retained V2 data owner access."),
        ("BuiltInCommonFwSelector.cs", "TrySelect", "BuiltInTpFlashMapCatalog.IcIds", 1, "Retained V2 data owner access."),
        ("BuiltInCommonFwSelector.cs", "TrySelect", "BuiltInTpFlashMapCatalog.TryGetNotProvidedIssue", 1, "Retained V2 data owner access."),
        ("BuiltInCommonFwSelector.cs", "TrySelect", "BuiltInTpFlashMapCatalog.TrySelect", 1, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ResolveAb", "layoutBundle.Compile", 1, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ResolveAb", "localBundle.CompileBankReplace", 1, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.Ab.cs", "ResolveAb", "localBundle.GetFirmwareFamily", 1, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.Context.cs", "CreateCtrlRamReplaceRunContext", "BuiltInPostbuildProfileCatalog.GetProfiles", 1, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.Context.cs", "CreateCtrlRamReplaceRunContext", "BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf", 2, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.cs", "CreateDisplay", "BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf", 1, "Retained V2 data owner access."),
        ("BuiltInCtrlRamAuthoringAdapter.cs", "CreateDisplay", "BuiltInTpFlashMapCatalog.GetRegionsOf", 1, "Retained V2 data owner access."),
        ("BuiltInFirmwareInspection.Metadata.cs", "ResolveDeclaredPostbuildProfileForDisplay", "BuiltInPostbuildProfileCatalog.GetProfiles", 1, "Retained V2 data owner access."),
        ("BuiltInFirmwareInspection.cs", "TryResolvePostbuildProfileForDisplay", "BuiltInPostbuildProfileCatalog.GetProfiles", 1, "Retained V2 data owner access."),
        ("BuiltInFirmwareInspection.cs", "TryResolvePostbuildProfileForDisplay", "BuiltInPostbuildProfileCatalog.TrySelectProfileForCommonFwVersion", 1, "Retained V2 data owner access."),
        ("BuiltInFirmwareSourceTpRegions.cs", "ReadTpFlashRegions", "BuiltInTpFlashMapCatalog.GetRegionsOf", 1, "Retained V2 data owner access."),
        ("BuiltInFirmwareSourceTpRegions.cs", "ReadTpFlashRegionsForPlan", "BuiltInTpFlashMapCatalog.GetRegionsForPlan", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "IsExpectedGeneralMergeV2Candidate", "registration.FamilyId", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "IsExpectedGeneralMergeV2Candidate", "registration.IcId", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "IsExpectedGeneralMergeV2Candidate", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "IsExpectedGeneralMergeV2Candidate", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "PlanGeneralMergeDraft", "registration.ProfileId", 2, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.GeneralReplace.Readiness.cs", "TryResolveGeneralReplaceRoute", "registration.IcId", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.cs", "GetGeneralMergeAdmission", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("BuiltInGeneralAuthoringPlanner.cs", "PlanGeneralReplace", "BuiltInTpFlashMapCatalog.GetRegionsOf", 2, "Retained V2 data owner access."),
        ("BuiltInPostbuildProfileResolver.cs", "TryResolvePostbuildProfile", "BuiltInPostbuildProfileCatalog.TrySelectProfileForCommonFwVersion", 1, "Retained V2 data owner access."),
        ("BuiltInSavedRuleAuthoring.cs", "GetGeneralReplaceSavedRuleReferenceSlotId", "registration.ReferenceSlotId", 1, "Retained V2 data owner access."),
        ("BuiltInSavedRuleAuthoring.cs", "LoadGeneralMergeSavedRule", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("BuiltInV2Bundle.cs", "GetSelectedBundleEvidence", "bundle.GetLoadedEvidence", 1, "Retained V2 data owner access."),
        ("BuiltInV2Bundle.cs", "LoadCatalog", "ProfileBundleLoader.Load", 1, "Retained V2 data owner access."),
        ("BuiltInV2Bundle.cs", "LoadSelected", "ProfileBundleLoader.Load", 2, "Retained V2 data owner access."),
        ("BuiltInV2Bundle.cs", "Select", "AcceptedPrebuiltProfileCatalog.TryAccept", 1, "Retained V2 data owner access."),
        ("BuiltInV2Bundle.cs", "TryGetBankReplaceAdmission", "local._catalog", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "Compile", "registration.MapSelectionPrerequisite", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "Compile", "registration.SelectionGroupMapVariantSetId", 2, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "CompileRegistration", "registration.TryCompile", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "GetDeclaredMapMetadataPlan", "registration.CreateExactMapMetadataPlan", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "GetDeclaredMapMetadataPlan", "registration.MapSelectionPrerequisite", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "GetMapSelectionPrerequisite", "registration.MapSelectionPrerequisite", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "TryGetAbAuthoringDefinition", "registration.TryGetAbAuthoringDefinition", 1, "Retained V2 data owner access."),
        ("BuiltInV2DynamicCompilationAdapter.cs", "TryGetSourceEnvelopeMapVariant", "registration.SourceEnvelopeBinding", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "BundleContentHash", "Bundle.ContentHash", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "BundleContentHash", "_bundle.ContentHash", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "Compile", "Bundle.CompileRuntimeReferenceReplace", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "CompileDeclaration", "_bundle.Compile", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "CompileDeclaration", "_bundle.CompileAbMergeFunctionOpen", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateExactMapMetadataPlan", "_bundle.CreateDeclaredMetadataPlan", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateMetadataPlan", "Bundle.CreateMetadataPlan", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateMetadataPlan", "_bundle.CreateMetadataPlan", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "GetFirmwareFamily", "_bundle.GetFirmwareFamily", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "GetMapBoundDeclaration", "_bundle.GetMapBoundDeclaration", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "GetMapCapacities", "_bundle.GetMapCapacities", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "GetMapVariants", "Bundle.GetMapVariants", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "GetMapVariants", "_bundle.GetMapVariants", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "HasReportClassificationMetadata", "_bundle.ProfileDeclaresMetadataPurpose", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "InputSelectionGroupMemberSlotIds", "_bundle.GetInputSelectionGroupMemberSlotIds", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "SourceEnvelopeBinding", "_bundle.GetSourceEnvelopeBinding", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "TryAdmitCompileRequest", "_bundle.GetSourceEnvelopeBinding", 1, "Retained V2 data owner access."),
        ("BuiltInV2RegistrationRegistry.cs", "TryGetAbAuthoringDefinition", "_bundle.TryGetAbAuthoringDefinition", 1, "Retained V2 data owner access."),
        ("CanonicalCapabilityDisclosureInventory.cs", "Create", "BuiltInPostbuildProfileCatalog.GetProfiles", 1, "Retained V2 data owner access."),
        ("CanonicalCapabilityDisclosureInventory.cs", "CreateFamilySummary", "registration.GetFirmwareFamily", 1, "Retained V2 data owner access."),
        ("CanonicalCapabilityDisclosureInventory.cs", "CreateFamilySummary", "registration.GetMapCapacities", 1, "Retained V2 data owner access."),
        ("CanonicalCapabilityDisclosureInventory.cs", "CreateFamilySummary", "registration.MapSelectionPrerequisite", 1, "Retained V2 data owner access."),
        ("CanonicalCapabilityDisclosureInventory.cs", "CreateFamilySummary", "registration.SourceEnvelopeBinding", 1, "Retained V2 data owner access."),
        ("CanonicalCapabilityDisclosureInventory.cs", "CreateFamilySummary", "registration.TryCompileEach", 1, "Retained V2 data owner access."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.InputSelectionGroupMemberSlotIds", 2, "Retained V2 data owner access."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CanonicalCompiledRouteInventory.cs", "Resolve", "registration.TryCompile", 1, "Retained V2 data owner access."),
        ("CanonicalCompiledRouteInventory.cs", "ResolveRegistration", "registration.WorkflowId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "layout.GetMapVariants", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "layout.IcId", 3, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "layout.ProfileId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "layout.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "layoutBundle.ContentHash", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "layoutBundle.TryGetBankReplaceAdmission", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "CreateCtrlRamDefinitions", "BuiltInPostbuildProfileCatalog.GetProfiles", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveCtrlRam", "bundle.ContentHash", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralMerge", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralMerge", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralReplace", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralReplace", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSelectionGroup", "registration.InputSelectionGroupMemberSlotIds", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSelectionGroup", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSelectionGroup", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSelectionGroup", "registration.SelectionGroupMapVariantSetId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSourceEnvelope", "registration.GetMapBoundDeclaration", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSourceEnvelope", "registration.InputSelectionGroupMemberSlotIds", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSourceEnvelope", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveSourceEnvelope", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "TryResolveCtrlRamEnvelopeTemplate", "standard.SourceEnvelopeBinding", 1, "Retained V2 data owner access."),
        ("CanonicalFullImageMetadataInventory.cs", "CreatePlans", "owner.ContentHash", 1, "Retained V2 data owner access."),
        ("CanonicalFullImageMetadataInventory.cs", "CreatePlans", "owner.CreateFullImageMetadataPlans", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "CreateRoutes", "standardRegistration.CreateExactMapMetadataPlan", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ResolveBaseNvtEndFlag", "bundle.GetFirmwareFamily", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ResolveBaseNvtEndFlag", "bundle.GetMapVariants", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateMemoryLayoutContext", "standardRegistration.BundleContentHash", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateMemoryLayoutContext", "standardRegistration.GetMapVariants", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateMemoryLayoutContext", "standardRegistration.IcId", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateMemoryLayoutContext", "standardRegistration.ProfileId", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateMemoryLayoutContext", "standardRegistration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateMemoryLayoutContext", "standardRegistration.WorkflowId", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateReportMetadataCounterpart", "standardRegistration.HasReportClassificationMetadata", 1, "Retained V2 data owner access."),
        ("CtrlRamV2RouteRegistry.cs", "ValidateReportMetadataCounterpart", "standardRegistration.IcId", 1, "Retained V2 data owner access."),
        ("GeneralReplaceV2Registration.PublishedParents.cs", "CreateExactParent", "Bundle.GetGeneralReplaceExactParent", 1, "Retained V2 data owner access."),
        ("IcBuiltInFirmwareSource.Tools.cs", "ReadPostbuildProfile", "BuiltInPostbuildProfileCatalog.All", 1, "Retained V2 data owner access."),
        ("IcBuiltInFirmwareSource.Tools.cs", "ReadTpFlashMap", "BuiltInTpFlashMapCatalog.TrySelect", 1, "Retained V2 data owner access."),
        ("V2BuiltInFirmwareSource.Tools.cs", "ReadPostbuildProfile", "BuiltInPostbuildProfileCatalog.All", 1, "Retained V2 data owner access."),
        ("V2BuiltInFirmwareSource.Tools.cs", "ReadTpFlashMap", "BuiltInTpFlashMapCatalog.TrySelect", 1, "Retained V2 data owner access."),
        ("V2BuiltInFirmwareSource.cs", "LoadConfigurationFamily", "registration.GetFirmwareFamily", 1, "Retained V2 data owner access."),
        ("V2BuiltInFirmwareSource.cs", "ReadGeneralMergeContracts", "registration.ProfileId", 1, "Retained V2 data owner access."),
        ("V2BuiltInFirmwareSource.cs", "ReadGeneralMergeContracts", "registration.ProfileVersion", 1, "Retained V2 data owner access."),
        ("../Bundles/AcceptedPrebuiltProfileCatalog.cs", "CopyRange", "ProfileBundleFileSnapshot.Copy", 1, "Retained V2 data owner access."),
        ("../Bundles/AcceptedPrebuiltProfileCatalog.cs", "TryAccept", "PrebuiltProfileCatalogCodec.TryDecode", 1, "Retained V2 data owner access."),
        ("../Bundles/AcceptedPrebuiltProfileCatalog.cs", "TryAccept", "ProfileBundleFileSnapshot.TryReadPrebuilt", 1, "Retained V2 data owner access."),
        ("../Bundles/ProfileBundleEntrySnapshotCollection.cs", "Capture", "ProfileBundleFileSnapshot.ReadEntry", 1, "Retained V2 data owner access."),
        ("../Bundles/ProfileBundleSnapshotSource.cs", "ReadManifest", "ProfileBundleFileSnapshot.ReadManifest", 1, "Retained V2 data owner access."),
        ("BuiltInV2Bundle.cs", "TrustIndex", "ProfileBundlePackageTrustIndexLoader.Load", 1, "Retained V2 data owner access."),
        ("CanonicalDynamicRouteInventory.cs", "ResolveGeneralMerge", "registration.FamilyId", 1, "Retained V2 family interpolation."),
    ];

    /// <summary>New read points, new consumer members and higher per-point counts all refuse.</summary>
    [Fact]
    public void V2RegistryReaderFilesCanOnlyShrink()
    {
        string root = Path.Combine(Root.FullName, "src");
        string[] unexpected = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal) && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal))
            .SelectMany(path => UnexpectedV2Reads(
                Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllText(path)))];

        Assert.All(RemainingV2Reads, static point => Assert.False(string.IsNullOrWhiteSpace(point.Fact)));
        Assert.All(RemainingV2Reads, point => Assert.True(File.Exists(Path.Combine(root, CompositionPath, point.File)), point.File));
        Assert.Empty(unexpected);
        Assert.True(RemainingV2Reads.Sum(static point => point.Count) <= 241, "Frozen total: 241 V2 reads; lower it as reads migrate.");
    }

    /// <summary>The same listed consumer cannot add a read, move it to a new member or read a new symbol.</summary>
    [Theory]
    [InlineData("TryResolve", "BuiltInV2BundleRegistry.All", 1, false)]
    [InlineData("TryResolve", "BuiltInV2BundleRegistry.All", 2, true)]
    [InlineData("AddedConsumer", "BuiltInV2BundleRegistry.All", 1, true)]
    [InlineData("TryResolve", "BuiltInV2BundleRegistry.NewFact", 1, true)]
    [InlineData("TryResolve", "CanonicalDynamicRouteInventory.CreateResolver()", 1, true)]
    public void V2ReaderRatchetDetectsNewReadsInsideListedFile(string member, string read, int count, bool refused)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(read);
        string source = "internal class Consumer\n{\n    internal object " + member +
            "()\n    {\n" + string.Concat(Enumerable.Repeat("        _ = " + read + ";\n", count)) + "    }\n}";
        Dictionary<(string Member, string Read), int> allowed = [];
        allowed[("TryResolve", "BuiltInV2BundleRegistry.All")] = 1;
        string[] unexpected = V2ReadDifferences("snippet", CountV2Reads(source), allowed);

        Assert.Equal(refused, unexpected.Length != 0);
    }

    /// <summary>A new file cannot regain direct, aliased or inventory access to the retained source.</summary>
    [Theory]
    [InlineData("BuiltInV2BundleRegistry.All", true)]
    [InlineData("BuiltInV2BundleRegistry.TrustIndex", true)]
    [InlineData("BuiltInV2RegistrationRegistry.GeneralMergeByIc", true)]
    [InlineData("CanonicalDynamicRouteInventory.CreateResolver()", true)]
    [InlineData("using Source = BuiltInV2BundleRegistry;", true)]
    [InlineData("firmwareSource.ReadAdmissionStatus()", false)]
    [InlineData("internal class BuiltInV2BundleRegistry {}", false)]
    [InlineData("CanonicalCapabilityDisclosureInventory.CreateFamilySummary(ic, families)", false)]
    public void V2ReaderRatchetDetectsForbiddenConsumers(string source, bool refused)
    {
        ArgumentNullException.ThrowIfNull(source);
        Assert.Equal(refused, UnexpectedV2Reads("NvtFwCombiner.Bootstrap/Consumer.cs", source).Length != 0);
    }

    /// <summary>The five audited bypass forms, renames, aliases and method groups exceed an unlisted file's zero budget.</summary>
    [Theory]
    [InlineData("_ = ProfileBundleLoader.Load(path, name, trust, limits);")]
    [InlineData("Accept(ProfileBundleFileSnapshot.TryReadPrebuilt);")]
    [InlineData("Accept(ProfileBundleFileSnapshot.ReadManifest);")]
    [InlineData("Accept(AcceptedPrebuiltProfileCatalog.TryAccept);")]
    [InlineData("BuiltInV2Bundle Bundle; Accept(Bundle.GetGeneralReplaceExactParent);")]
    [InlineData("BuiltInV2Bundle _bundle; _ = _bundle.GetMapVariants();")]
    [InlineData("BuiltInV2Registration renamed; Accept(renamed.CreateExactMapMetadataPlan);")]
    [InlineData("BuiltInV2Registration renamed; _ = $\"{renamed.IcId}\";")]
    [InlineData("BuiltInV2Registration original; var alias = original; Accept(alias.GetMapVariants);")]
    [InlineData("Accept(BuiltInPostbuildProfileCatalog.GetProfiles);")]
    [InlineData("Accept(BuiltInTpFlashMapCatalog.TrySelect);")]
    public void V2ReaderRatchetRejectsAuditedBypasses(string statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        Assert.NotEmpty(UnexpectedV2Reads("Consumer.cs", "internal class C\n{\n    private void Read() { " + statement + " }\n}"));
    }

    /// <summary>A removed read leaves a stale allowance, and multiline tuple returns retain their own member.</summary>
    [Fact]
    public void V2ReaderRatchetRejectsStaleAllowancesAndKeepsMultilineMembers()
    {
        const string source = "internal class C\n{\n    private static IEnumerable<(\n        object Bundle,\n        object Registration)> SelectRegistrations()\n    {\n        return BuiltInV2BundleRegistry.TrustIndex;\n    }\n}";
        Dictionary<(string Member, string Read), int> actual = CountV2Reads(source);
        Dictionary<(string Member, string Read), int> allowed = new(actual);
        Assert.Equal(1, actual[("SelectRegistrations", "BuiltInV2BundleRegistry.TrustIndex")]);
        allowed[("Removed", "BuiltInV2BundleRegistry.All")] = 1;
        _ = Assert.Single(V2ReadDifferences("snippet", actual, allowed));
        Assert.Empty(CountV2Reads("internal class BuiltInV2BundleRegistry {} // BuiltInV2BundleRegistry.All\n" +
            "_ = CanonicalCapabilityDisclosureInventory.CreateFamilySummary(ic, families);"));
    }

    private static string[] UnexpectedV2Reads(string path, string source)
    {
        Dictionary<(string Member, string Read), int> actual = CountV2Reads(source);
        Dictionary<(string Member, string Read), int> allowed = RemainingV2Reads
            .Where(point => point.File == Path.GetRelativePath(CompositionPath, path).Replace('\\', '/'))
            .ToDictionary(static point => (point.Member, point.Read), static point => point.Count);
        return V2ReadDifferences(path, actual, allowed);
    }

    private static string[] V2ReadDifferences(string path, Dictionary<(string Member, string Read), int> actual,
        Dictionary<(string Member, string Read), int> allowed)
    {
        return [.. actual.Keys.Union(allowed.Keys).Where(key => actual.GetValueOrDefault(key) != allowed.GetValueOrDefault(key))
            .Select(key => $"{path}:{key.Member}: {key.Read} has {actual.GetValueOrDefault(key)} reads; " +
                $"allowed {allowed.GetValueOrDefault(key)} (remove stale allowances).")];
    }

    private static Dictionary<(string Member, string Read), int> CountV2Reads(string source)
    {
        string code = V2Comments().Replace(source, static match => new string('\n', match.Value.Count(static value => value == '\n')));
        Match[] members = [.. V2ConsumerMembers().Matches(code).Cast<Match>()];
        Dictionary<(string Member, string Read), int> counts = [];
        Match[] declarations = [.. V2ReceiverDeclarations().Matches(code).Cast<Match>(),
            .. code.Contains("partial class GeneralReplaceV2Registration", StringComparison.Ordinal)
                ? V2ReceiverDeclarations().Matches(ReadText("src/" + CompositionPath + "BuiltInV2RegistrationRegistry.cs"))
                    .Where(static declaration => declaration.Groups["field"].Success)
                : []];
        Dictionary<string, string> receivers = declarations
            .GroupBy(static declaration => declaration.Groups["name"].Value, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.First().Groups["type"].Value, StringComparer.Ordinal);
        foreach (Match alias in V2ReceiverAliases().Matches(code))
        {
            if (receivers.TryGetValue(alias.Groups["origin"].Value, out string? type))
            {
                receivers[alias.Groups["name"].Value] = type;
            }
        }
        string instancePattern = receivers.Count == 0 ? "(?!)" : @"(?<![\w.])(?:" +
            string.Join('|', receivers.Keys.Select(Regex.Escape)) + @")\s*\.\s*(?:Bundle\s*\.\s*\w+|ExactParent\s*\.\s*\w+|\w+)";
        Regex symbols = new(V2ReadSymbols().ToString() + "|" + instancePattern, RegexOptions.CultureInvariant);
        foreach (Match read in symbols.Matches(code))
        {
            string member = members.LastOrDefault(candidate => candidate.Index < read.Index)?.Groups["name"].Value ?? "<declaration>";
            string symbol = V2Whitespace().Replace(read.Value, string.Empty);
            string receiver = symbol.Split('.')[0];
            if (!V2ReadSymbols().IsMatch(read.Value) &&
                !declarations.Any(declaration => declaration.Groups["name"].Value == receiver &&
                    (declaration.Groups["field"].Success ||
                     members.LastOrDefault(candidate => candidate.Index < declaration.Index)?.Groups["name"].Value == member)) &&
                !V2ReceiverAliases().Matches(code).Any(alias => alias.Groups["name"].Value == receiver))
            {
                continue;
            }
            if (!symbol.Contains('.', StringComparison.Ordinal) && !V2TypeAliasPrefix().IsMatch(code[..read.Index]))
            {
                continue;
            }
            // These are an IC-only projection, a nested type annotation and a pure byte decoder, respectively.
            if (symbol is "CanonicalCapabilityDisclosureInventory.CreateFamilySummary" or
                "BuiltInTpFlashMapCatalog.Catalog" or "BuiltInPostbuildProfileCatalog.Load")
            {
                continue;
            }
            (string Member, string Read) key = (member, symbol);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        return counts;
    }

    // These are forbidden source symbols, not an alternative C# parser. Member boundaries
    // follow this repository's four-space top-level declarations; unrecognized locations refuse.
    [GeneratedRegex(@"^    (?:public|internal|private|protected)\s+(?:(?:static|readonly|sealed|partial|async|override)\s+)*(?:[^\n=;{}()]*?(?:\([^=;{}()]*\)[^\n=;{}()]*)?\s+)?(?<name>\w+)(?:<[^\n>]+>)?\s*(?=[(={])",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex V2ConsumerMembers();

    [GeneratedRegex(@"\b(?:BuiltInV2BundleRegistry|BuiltInV2RegistrationRegistry|BuiltInV2StandardMergeDiscovery|CtrlRamV2RouteRegistry|CanonicalCompiledRouteInventory|CanonicalDynamicRouteInventory|CanonicalFullImageMetadataInventory|CanonicalCapabilityDisclosureInventory|ProfileBundlePackageTrustIndexLoader|PrebuiltProfileCatalogCodec|ProfileBundleFileSnapshot|ProfileBundleLoader|AcceptedPrebuiltProfileCatalog|BuiltInPostbuildProfileCatalog|BuiltInTpFlashMapCatalog)\b(?:\s*\.\s*\w+)?|\bregistration\s*\.\s*(?:Bundle\s*\.\s*\w+|ExactParent\s*\.\s*\w+|SavedRuleAdmissionContext|Compile|GetMapVariants|CreateMetadataPlan|BundleContentHash|ProfileContentHash)|\bpostbuildProfile\s*\.\s*FirmwareConfigWriteRoute",
        RegexOptions.CultureInvariant)]
    private static partial Regex V2ReadSymbols();

    [GeneratedRegex(@"//[^\r\n]*|/\*[\s\S]*?\*/", RegexOptions.CultureInvariant)]
    private static partial Regex V2Comments();

    [GeneratedRegex(@"(?<field>^    (?:private|internal)\s+(?:readonly\s+)?)?\b(?<type>BuiltInV2Bundle|BuiltInV2Registration|GeneralMergeV2CandidateRegistration|GeneralReplaceV2Registration)\??\s+(?<name>\w+)\b(?!\s*\()", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex V2ReceiverDeclarations();

    [GeneratedRegex(@"\b(?<name>\w+)\s*=\s*(?<origin>\w+)\s*;", RegexOptions.CultureInvariant)]
    private static partial Regex V2ReceiverAliases();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex V2Whitespace();

    [GeneratedRegex(@"\busing\s+\w+\s*=\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex V2TypeAliasPrefix();
}

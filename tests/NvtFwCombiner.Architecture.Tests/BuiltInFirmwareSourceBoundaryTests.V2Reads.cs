// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Ratchets named V2 read points until the IC source owns their remaining facts.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    private const string CompositionPath = "NvtFwCombiner.Infrastructure/Composition/";

    // Frozen at c8eb63dce. Delete entries and lower counts as reads migrate; never add or raise them.
    // The next migration moves these facts to IC before removing V2. Pure projections and
    // declarations are identified explicitly so they cannot become uncounted state readers.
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
        ("BuiltInCtrlRamAuthoringAdapter.Context.cs", "CreateCtrlRamReplaceRunContext", "CtrlRamV2RouteRegistry.TryResolve", 1,
            "V2 CtrlRAM branch association and source-envelope map."),
        ("BuiltInCtrlRamAuthoringAdapter.Context.cs", "CreateCtrlRamReplaceRunContext", "BuiltInV2BundleRegistry.All", 1,
            "V2 CtrlRAM branch association and source-envelope map."),
        ("BuiltInCtrlRamAuthoringAdapter.Context.cs", "CreateCtrlRamReplaceRunContext", "CanonicalDynamicRouteInventory.TryResolveCtrlRamEnvelopeTemplate", 1,
            "V2 CtrlRAM branch association and source-envelope map."),
        ("BuiltInCtrlRamAuthoringAdapter.FirmwareVersion.cs", "TryCreateCtrlRamFirmwareVersionWritePlan", "postbuildProfile.FirmwareConfigWriteRoute", 2,
            "V2 firmware-version edit propagation route."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "IsAcceptedCtrlRamCapability", "CtrlRamV2RouteRegistry.TryResolve", 1,
            "V2 CtrlRAM accepted branch association."),
        ("BuiltInCtrlRamAuthoringAdapter.V2.cs", "IsAcceptedCtrlRamCapability", "CanonicalDynamicRouteInventory.ResolveCtrlRamIdentity", 1,
            "V2 CtrlRAM accepted branch association."),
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
        ("BuiltInGeneralAuthoringPlanner.cs", "GetGeneralMergeDefaultOutputInitializer", "BuiltInV2StandardMergeDiscovery.TryGetBuiltInV2StandardMergeAuthoringDefaultCapacity", 1,
            "V2 Standard Merge default output capacity."),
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
        ("BuiltInGeneralAuthoringPlanner.GeneralMerge.V2.cs", "PlanGeneralMergeDraft", "registration.Bundle.CompileLogicalOutput", 1,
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
        ("BuiltInV2Bundle.cs", "<declaration>", "BuiltInV2BundleRegistry", 1,
            "Retained V2 owner declaration; no state read."),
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
        ("BuiltInV2RegistrationRegistry.cs", "<declaration>", "BuiltInV2RegistrationRegistry", 1,
            "Retained V2 owner declaration; no state read."),
        ("BuiltInV2RegistrationRegistry.cs", "GeneralMergeByIc", "BuiltInV2BundleRegistry.All", 1,
            "V2 General Merge bundle registrations."),
        ("BuiltInV2RegistrationRegistry.cs", "GeneralReplaceByIc", "BuiltInV2BundleRegistry.All", 1,
            "V2 General Replace bundle registrations."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateRegistrations", "BuiltInV2BundleRegistry.All", 1,
            "V2 package trust index and registered bundles."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateRegistrations", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 package trust index and registered bundles."),
        ("BuiltInV2RegistrationRegistry.cs", "CreateProfileSummary", "CanonicalCapabilityDisclosureInventory.CreateProfileSummary", 1,
            "Pure profile projection; reads only the supplied composition."),
        ("CanonicalCapabilityDisclosureInventory.cs", "<declaration>", "CanonicalCapabilityDisclosureInventory", 1,
            "Retained V2 owner declaration; no state read."),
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
        ("CanonicalCapabilityDisclosureInventory.Families.cs", "<declaration>", "CanonicalCapabilityDisclosureInventory", 1,
            "Retained V2 owner declaration; no state read."),
        ("CanonicalCapabilityDisclosureInventory.ProfileSummaries.cs", "<declaration>", "CanonicalCapabilityDisclosureInventory", 1,
            "Retained V2 owner declaration; no state read."),
        ("CanonicalCapabilityResolution.StandardMerge.cs", "<declaration>", "BuiltInV2StandardMergeDiscovery", 1,
            "Retained V2 owner declaration; no state read."),
        ("CanonicalCapabilityResolution.StandardMerge.cs", "TryGetBuiltInV2StandardMergeAuthoringDefaultCapacity", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 Standard Merge capacity policy."),
        ("CanonicalCompiledRouteInventory.cs", "<declaration>", "CanonicalCompiledRouteInventory", 1,
            "Retained V2 owner declaration; no state read."),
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
        ("CanonicalDynamicRouteInventory.Banks.cs", "<declaration>", "CanonicalDynamicRouteInventory", 1,
            "Retained V2 owner declaration; no state read."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "FindBankReplaceBinding", "CtrlRamV2RouteRegistry.All", 2,
            "V2 CtrlRAM definitions for AB branch association."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "BuiltInV2BundleRegistry.All", 2,
            "V2 AB and local bundle identities and bank authority."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "BuiltInV2RegistrationRegistry.AbMerge", 1,
            "V2 AB and local bundle identities and bank authority."),
        ("CanonicalDynamicRouteInventory.Banks.cs", "CreateBankReplaceBindings", "registration.BundleContentHash", 1,
            "V2 AB and local bundle identities and bank authority."),
        ("CanonicalDynamicRouteInventory.cs", "<declaration>", "CanonicalDynamicRouteInventory", 1,
            "Retained V2 owner declaration; no state read."),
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
        ("CanonicalFullImageMetadataInventory.cs", "<declaration>", "CanonicalFullImageMetadataInventory", 1,
            "Retained V2 owner declaration; no state read."),
        ("CanonicalFullImageMetadataInventory.cs", "Create", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 full-image metadata inventory."),
        ("CanonicalFullImageMetadataInventory.cs", "CreatePlans", "BuiltInV2BundleRegistry.All", 1,
            "V2 full-image metadata eligibility and definitions."),
        ("CtrlRamV2RouteRegistry.cs", "<declaration>", "CtrlRamV2RouteRegistry", 1,
            "Retained V2 owner declaration; no state read."),
        ("CtrlRamV2RouteRegistry.cs", "ResolveBaseNvtEndFlag", "BuiltInV2BundleRegistry.All", 1,
            "V2 Base metadata and end-flag branch facts."),
        ("CtrlRamV2RouteRegistry.cs", "CreateRoutes", "BuiltInV2BundleRegistry.TrustIndex", 1,
            "V2 package trust index and CtrlRAM routes."),
        ("CtrlRamV2RouteRegistry.cs", "CreateRoute", "BuiltInV2RegistrationRegistry.StandardMergeByIc", 1,
            "V2 Standard counterpart registration."),
        ("IcBuiltInFirmwareSource.Disclosure.cs", "ReadDisclosureFamilies", "CanonicalCapabilityDisclosureInventory.CreateFamilySummary", 1,
            "Pure family projection; reads only IC-supplied families."),
        ("IcBuiltInFirmwareSource.Disclosure.cs", "ReadDeclaredSummary", "CanonicalCapabilityDisclosureInventory.CreateProfileSummary", 1,
            "Pure profile projection; reads only IC-supplied compositions."),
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
        Assert.Empty(unexpected);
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
        string source = "internal class Consumer\n{\n    internal object " + member +
            "()\n    {\n" + string.Concat(Enumerable.Repeat("        _ = " + read + ";\n", count)) + "    }\n}";
        string[] unexpected = UnexpectedV2Reads(CompositionPath + "BuiltInCanonicalMetadataDefinitionResolver.cs", source);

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
    public void V2ReaderRatchetDetectsForbiddenConsumers(string source, bool refused)
    {
        Assert.Equal(refused, UnexpectedV2Reads("NvtFwCombiner.Bootstrap/Consumer.cs", source).Length != 0);
    }

    private static string[] UnexpectedV2Reads(string path, string source)
    {
        Dictionary<(string Member, string Read), int> actual = CountV2Reads(source);
        Dictionary<(string Member, string Read), int> allowed = RemainingV2Reads
            .Where(point => path == CompositionPath + point.File)
            .ToDictionary(static point => (point.Member, point.Read), static point => point.Count);
        return [.. actual.Where(point => point.Value > allowed.GetValueOrDefault(point.Key))
            .Select(point => $"{path}:{point.Key.Member}: {point.Key.Read} has {point.Value} reads; " +
                $"allowed {allowed.GetValueOrDefault(point.Key)}.")];
    }

    private static Dictionary<(string Member, string Read), int> CountV2Reads(string source)
    {
        string code = V2Comments().Replace(source, string.Empty);
        Match[] members = [.. V2ConsumerMembers().Matches(code).Cast<Match>()];
        Dictionary<(string Member, string Read), int> counts = [];
        foreach (Match read in V2ReadSymbols().Matches(code))
        {
            string member = members.LastOrDefault(candidate => candidate.Index < read.Index)?.Groups["name"].Value ?? "<declaration>";
            string symbol = V2Whitespace().Replace(read.Value, string.Empty);
            (string Member, string Read) key = (member, symbol);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        return counts;
    }

    // These are forbidden source symbols, not an alternative C# parser. Member boundaries
    // follow this repository's four-space top-level declarations; unrecognized locations refuse.
    [GeneratedRegex(@"^    (?:public|internal|private|protected)\s+(?:(?:static|readonly|sealed|partial|async|override)\s+)*(?:[^\n=;{}]*?\s+)?(?<name>\w+)(?:<[^\n>]+>)?\s*(?=[(={])",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex V2ConsumerMembers();

    [GeneratedRegex(@"\b(?:BuiltInV2BundleRegistry|BuiltInV2RegistrationRegistry|BuiltInV2StandardMergeDiscovery|CtrlRamV2RouteRegistry|CanonicalCompiledRouteInventory|CanonicalDynamicRouteInventory|CanonicalFullImageMetadataInventory|CanonicalCapabilityDisclosureInventory)\b(?:\s*\.\s*\w+)?|\bregistration\s*\.\s*(?:Bundle\s*\.\s*\w+|ExactParent\s*\.\s*\w+|SavedRuleAdmissionContext|Compile|GetMapVariants|CreateMetadataPlan|BundleContentHash|ProfileContentHash)|\bpostbuildProfile\s*\.\s*FirmwareConfigWriteRoute",
        RegexOptions.CultureInvariant)]
    private static partial Regex V2ReadSymbols();

    [GeneratedRegex(@"//[^\r\n]*|/\*[\s\S]*?\*/", RegexOptions.CultureInvariant)]
    private static partial Regex V2Comments();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex V2Whitespace();
}

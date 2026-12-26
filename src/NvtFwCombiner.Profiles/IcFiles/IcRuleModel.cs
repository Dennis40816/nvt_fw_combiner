// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

// All collections are immutable snapshots. These are source declarations, not a
// second execution model; only Domain CompositionPlan is executable.
internal sealed record IcRuleCatalog(
    ImmutableDictionary<string, IcFacts> Ics,
    ImmutableDictionary<string, IcRule> Rules,
    ImmutableDictionary<string, IcInvocation> Invocations)
{
    private readonly ImmutableDictionary<string, (IcPublishedRoute Route, IcCatalogRouteFacts Facts)> _published = [];

    internal ImmutableArray<IcPublishedRoute> PublishedRoutes { get; init; } = [];
    internal ImmutableArray<IcVendorCapability> VendorCapabilities { get; init; } = [];

    internal IcRuleCatalog(IcRuleCatalog source, List<(IcPublishedRoute Route, SourceMark Mark)> routes)
        : this(source.Ics, source.Rules, source.Invocations)
    {
        VendorCapabilities = source.VendorCapabilities;
        // Selection applies static traces from the complete declaration set. Proofs must bind to this instance.
        PublishedRoutes = [.. routes.Select(static item => item.Route)];
        IcCatalogProjectionResult result = IcCatalogProjector.Project(this, PublishedRoutes.Select(static row => row.Publication));
        if (result.Projection is not { } projection)
        {
            IcCatalogIssue issue = result.Issues[0];
            (IcPublishedRoute route, SourceMark mark) = routes.First(item => item.Route.Publication.Axes == issue.Axes);
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, route.RouteId)
            {
                ProjectionError = issue.SourceError,
            });
        }
        Dictionary<IcCatalogRouteAxes, IcCatalogRouteFacts> facts = projection.Routes.ToDictionary(static row => row.Axes);
        _published = PublishedRoutes.ToImmutableDictionary(static row => row.RouteId,
            row => (row, facts[row.Publication.Axes]), StringComparer.Ordinal);
    }

    internal (IcPublishedRoute Route, IcCatalogRouteFacts Facts)? FindPublishedRoute(string routeId)
    {
        return _published.TryGetValue(routeId, out (IcPublishedRoute Route, IcCatalogRouteFacts Facts) published) ? published : null;
    }
}

internal sealed partial record IcFacts(
    string SourcePath,
    ImmutableArray<string> IcIds,
    IcTopology? Topology,
    ImmutableDictionary<string, IcLayout> Layouts,
    ImmutableDictionary<string, IcRuleBinding> Bindings)
{
    internal ImmutableArray<long> Sizes { get; init; } = [];

    internal ImmutableDictionary<string, IcReadView> ReadViews { get; init; } = [];
    internal ImmutableDictionary<string, string> IdentityAliases { get; init; } = [];
}

internal sealed record IcTopology(string Kind, long MinimumCount, long? MaximumCount);

internal sealed record IcExtent(long? Length, string? Reference, string? Setting)
{
    internal bool LongestInputLength { get; init; }
}

internal sealed record IcLayout(
    string Id,
    IcExtent Size,
    ImmutableDictionary<string, IcRegion> Regions,
    ImmutableDictionary<string, IcInput> Inputs,
    ImmutableDictionary<string, long> Extents,
    ImmutableArray<IcIntegrity> Integrity,
    ImmutableArray<IcLocatedField> Fields,
    ImmutableArray<IcCheck> Checks,
    ImmutableArray<IcBank> Banks,
    ImmutableArray<IcBankProcessing> BankProcessing,
    ImmutableArray<IcFileError> RegionIssues,
    SourceMark Mark)
{
    internal BankReferenceFinalizationKind BankFinalization => BankProcessing.Any(static bank =>
        bank.AddressRebases.Any(static rebase => !rebase.Restore))
        ? BankReferenceFinalizationKind.RunAbHeaderProcessor : BankReferenceFinalizationKind.RestoreAddresses;

    internal string RegionContainment { get; init; } = "strict";

    internal ImmutableArray<string>? MetadataMembership { get; init; }

    // A changed declaration must not inherit the previous layout's checked geometry.
    public ImmutableDictionary<string, IcRegion> Regions
    {
        get;
        init
        {
            field = value;
            if (PhysicalRegions.IsEmpty) { Geometry = null; }
        }
    } = Regions;

    internal ImmutableArray<IcRegion> PhysicalRegions
    {
        get;
        init
        {
            field = value;
            Geometry = null;
        }
    } = [];

    internal FirmwareMapGeometry? Geometry { get; init; }
    internal string? ReadViewId { get; init; }
    internal ImmutableArray<string> AdditionalDeliveryKinds { get; init; }
    internal ByteRange? AdditionalDeliveryFill { get; init; }

    internal IcSourceEnvelope? SourceEnvelope { get; init; }
    internal ImmutableArray<IcSourceCheck> SourceChecks { get; init; } = [];
    internal ImmutableArray<string> MutableSpaceOrder { get; init; } = [];
}

internal sealed record IcCheck(
    string Id, IcAddressedRange StoredAt, ImmutableArray<IcAddressedRange> Covers,
    bool CoverageUnknown, string Algorithm, string? Reason);

internal sealed record IcBank(string Id, long Start)
{
    // The map region instance that owns the relocation of this bank, when it
    // is not the bank region itself. Its base is the bank start.
    internal string? RegionInstance { get; init; }

    internal string? TpCodeRegion { get; init; }

    internal string InstanceId => RegionInstance ?? Id;
}

internal sealed record IcBankProcessing(
    string Bank, string RuleId, ImmutableArray<IcAddressRebase> AddressRebases, string? Finalize);

internal sealed record IcAddressRebase(IcEndpoint StoredAt, long ImageBase, long LocalBase, bool Restore);

internal sealed record IcRegion(
    string Id,
    string Space,
    ByteRange Range,
    string? Kind,
    string? Owner,
    string? Parent,
    string? Access,
    long? Alignment,
    string Origin,
    SourceMark Mark)
{
    internal string? WriteConstraint { get; init; }
}

internal sealed record IcInput(
    string Id,
    string Kind,
    bool Required,
    ImmutableArray<long> Sizes,
    long? MinimumLength,
    long? MaximumLength,
    string TooShort,
    byte? Padding,
    string TooLong,
    long MinimumCount,
    long? MaximumCount,
    ImmutableArray<long> ContainerSizes);

internal sealed record IcIntegrity(
    string Id, string? Run, string? Kind, string? Reason,
    ImmutableArray<IcAddressedRange> ReadLocations,
    ImmutableArray<IcAddressedRange> WriteLocations)
{
    internal ImmutableArray<string> Sources { get; init; } = [];
    internal ImmutableArray<string> ProcessorStages { get; init; } = [];
}

internal sealed record IcAddressedRange(string Space, ByteRange Range);

internal sealed record IcLocatedField(string Id, string DefinitionId, bool Required, IcMetadataField Resolved)
{
    internal string? SourceDefinitionId { get; init; }
}

internal sealed record IcMetadataField(
    string Id, string Kind, bool Required, IcLocator? At,
    ImmutableArray<IcMetadataField> Fields, YamlMapping Declaration)
{
    internal string? SourceName { get; init; }
}

internal abstract record IcLocator
{
    internal sealed record Range(IcEndpoint Endpoint, string? Within = null) : IcLocator;
    internal sealed record Marker(string Space, IcEndpoint Search, ImmutableArray<byte> Bytes,
        long Offset, long Length, string Within, string Match, long? MatchCount) : IcLocator;
    internal sealed record Selected(string Space, string FromFields, long Length, string Within,
        ImmutableArray<IcLocatorCase> Cases) : IcLocator;
    internal sealed record Group(ImmutableArray<IcLocatorMember> Locations) : IcLocator;
}

internal sealed record IcLocatorCase(IcWhen When, IcEndpoint Anchor, IcEndpoint Result);
internal sealed record IcLocatorMember(string Id, IcLocator? At);

internal sealed record IcRuleBinding(
    string Id,
    ImmutableArray<string> IcRefs,
    string RuleId,
    ImmutableArray<IcVariant> Variants,
    ImmutableArray<IcPlanBinding> Plans,
    SourceMark Mark)
{
    internal string? ContractId { get; init; }
}

internal sealed record IcVariant(string Id, ImmutableArray<IcVariantCase> Cases);

internal sealed record IcVariantCase(IcWhen When, string LayoutId);

internal sealed record IcPlanBinding(string LayoutId, string PlanId, string NamingId)
{
    internal ImmutableArray<IcIntegrity> Integrity { get; init; } = [];
}

internal sealed record IcRule(
    string Id,
    ImmutableArray<string> IcRefs,
    ImmutableDictionary<string, IcRulePlan> Plans,
    ImmutableDictionary<string, IcNaming> Naming)
{
    internal ImmutableArray<IcIntegrity> Integrity { get; init; } = [];
    internal ImmutableDictionary<string, IcViewContract> Contracts { get; init; } = [];
    internal string? DefaultContractId { get; init; }
}

internal enum IcInitialKind { Blank, Clone }

internal sealed record IcInitial(
    IcInitialKind Kind, byte? Fill, string? Input, IcExtent? Length,
    string? Root, IcExtent? SizeWithoutSource);

// Kind is the declared workflow id. Unknown kinds have no compilation context.
internal readonly record struct PlanKindTraits(V2CompilationContextKind? Context, bool IsAb)
{
    internal static PlanKindTraits For(string kind)
    {
        return kind switch
        {
            ExperienceIds.StandardMerge => new(V2CompilationContextKind.ResolvedMap, IsAb: false),
            ExperienceIds.AbMerge => new(V2CompilationContextKind.ResolvedMap, IsAb: true),
            ExperienceIds.GeneralMerge => new(V2CompilationContextKind.LogicalOutput, IsAb: false),
            ExperienceIds.CtrlRamReplace => new(V2CompilationContextKind.RuntimeReferenceReplace, IsAb: false),
            _ => default,
        };
    }

    internal bool IsLogical => Context == V2CompilationContextKind.LogicalOutput;
    internal bool IsReference => Context == V2CompilationContextKind.RuntimeReferenceReplace;
    internal bool IsMapBound => Context == V2CompilationContextKind.ResolvedMap;
    internal bool IsCtrlRam => IsReference;
    internal bool IsStandard => IsMapBound && !IsAb;
}

internal sealed record IcRulePlan(
    string Id,
    string Kind,
    ImmutableArray<string> UsesInputs,
    IcInitial Initial,
    ImmutableArray<IcSetting> Settings,
    ImmutableArray<IcMappingPolicy> UserMappings,
    ImmutableArray<IcSetting> OptionDefaults,
    ImmutableArray<IcStep> Pre,
    ImmutableArray<IcStep> Steps,
    ImmutableArray<IcStep> Post,
    SourceMark Mark)
{
    internal PlanKindTraits Traits => PlanKindTraits.For(Kind);
    internal bool UsesRuntimeMappings => Traits.IsCtrlRam && !UserMappings.IsEmpty;
    internal IEnumerable<IcStep> AllSteps => Pre.Concat(Steps).Concat(Post);

    internal bool RequireAddendSource { get; init; }
}

internal abstract record IcSetting
{
    private IcSetting(string id) { Id = id; }

    internal string Id { get; }
    internal virtual IcFactValue? Default => null;
    internal abstract bool Accepts(IcFactValue value, SourceMark mark);

    internal sealed record Toggle(string Id, bool DefaultValue) : IcSetting(Id)
    {
        internal override IcFactValue Default => IcFactValue.Boolean(DefaultValue);
        internal override bool Accepts(IcFactValue value, SourceMark mark)
        {
            return value.Kind == YamlScalarKind.Boolean;
        }
    }

    internal sealed record Choice(string Id, string DefaultValue, ImmutableArray<string> Values) : IcSetting(Id)
    {
        internal override IcFactValue Default => IcFactValue.String(DefaultValue);
        internal override bool Accepts(IcFactValue value, SourceMark mark)
        {
            return value.Kind == YamlScalarKind.String && Values.Contains(value.Text, StringComparer.Ordinal);
        }
    }

    internal sealed record HexLength(string Id, long MinimumLength, long MaximumLength) : IcSetting(Id)
    {
        internal override bool Accepts(IcFactValue value, SourceMark mark)
        {
            if (value.Kind != YamlScalarKind.String)
            {
                return false;
            }

            ulong length = IcDocument.Value(HexRangeParser.ParseUnsigned(value.Text, mark));
            return length >= (ulong)MinimumLength && length <= (ulong)MaximumLength;
        }
    }

    internal sealed record FillByte(string Id) : IcSetting(Id)
    {
        internal override IcFactValue Default { get; } = IcFactValue.Integer(GeneralMergeOutputInitializer.DefaultFillByte);
        internal override bool Accepts(IcFactValue value, SourceMark mark)
        {
            return value.Kind == YamlScalarKind.Integer && IcRuleSelector.ParseInteger(value) is >= 0 and <= byte.MaxValue;
        }
    }
}

internal sealed record IcMappingPolicy(
    string Input, string Root, ImmutableArray<string> AllowedRegions,
    OverlapPolicy Overlap, string LengthPolicy, string OnProtected);

internal enum IcStepKind { Copy, Replace, Fill, Patch, Transform, Integrity, Initialize, Overlay, CheckNonUniform }

internal abstract record IcEndpoint(string Space, SourceMark Mark)
{
    internal sealed record WholeInput(string Space, SourceMark Mark) : IcEndpoint(Space, Mark);
    internal sealed record Region(string Space, string RegionId, long Offset, long? Length, SourceMark Mark) : IcEndpoint(Space, Mark);
    internal sealed record Absolute(string Space, ByteRange Range, SourceMark Mark) : IcEndpoint(Space, Mark);
}

internal sealed partial record IcStep(
    IcStepKind Kind, string? Id, IcWhen When, OverlapPolicy? Overlap, SourceMark Mark)
{
    internal IcEndpoint? From { get; init; }
    internal IcEndpoint? To { get; init; }
    internal string? InitializeTargetSpace { get; init; }
    internal ImmutableArray<IcEndpoint> OverlaySources { get; init; } = [];
    internal byte? Fill { get; init; }
    internal string? Scalar { get; init; }
    internal string? Encoding { get; init; }
    internal long? Addend { get; init; }
    internal ScalarTransformAddendSource? AddendSource { get; init; }
    internal string? Run { get; init; }
    internal IcInitial? Initial { get; init; }
    internal ImmutableArray<string> FromFields { get; init; } = [];
    internal string? Diagnostic { get; init; }
}

internal sealed record IcWhen(ImmutableArray<WhenCondition<IcFactValue>> Conditions);

// The scalar kind is retained: boolean true, integer 1 and string "1" differ.
internal sealed record IcFactValue(YamlScalarKind Kind, string Text)
{
    internal static IcFactValue String(string value)
    {
        return new IcFactValue(YamlScalarKind.String, value);
    }

    internal static IcFactValue Integer(long value)
    {
        return new IcFactValue(YamlScalarKind.Integer, value.ToString(CultureInfo.InvariantCulture));
    }

    internal static IcFactValue Boolean(bool value)
    {
        return new IcFactValue(YamlScalarKind.Boolean, value ? "true" : "false");
    }
}

internal sealed record IcNaming(string Id, string Template, bool Locked, ImmutableArray<IcNamingToken> Tokens)
{
    internal string? RuleId { get; init; }
    internal string? ArtifactType { get; init; }
    internal string? InvalidCharacters { get; init; }
    internal SourceMark Mark { get; init; }
}

internal sealed record IcNamingToken(
    string Id, string? Fact, string? FromFields, string? Formatter,
    string? MissingText, ImmutableArray<IcNamingCase> Cases)
{
    internal string? SourceKind { get; init; }
    internal ImmutableArray<string> MetadataBindings { get; init; } = [];
    internal string? MetadataSpace { get; init; }
    internal SourceMark Mark { get; init; }
}

internal sealed record IcNamingCase(IcWhen When, string Text);

internal abstract record IcInvocation(string Id);

internal sealed record IcExternalInvocation(
    string Id, string Kind, string ToolId, string InvocationId,
    IcEndpoint Stage, ImmutableArray<IcEndpoint> MayRead, ImmutableArray<IcEndpoint> MayWrite,
    ImmutableArray<IcStep> Pre, ImmutableArray<IcToolCommand> Commands,
    ImmutableArray<IcToolArtifact> Artifacts,
    IcPlacement? Placement,
    IcToolMetadata Tool) : IcInvocation(Id);

internal sealed record IcPlacement(
    string Marker, IcEndpoint Within, long Length,
    ImmutableArray<IcExpectedPlacement> ExpectedStart, string OnMismatch);

internal sealed record IcExpectedPlacement(long IcCount, IcEndpoint At);

internal sealed record IcToolMetadata(string? Version, string? Architecture, string? Platform);

internal sealed record IcToolCommand(
    string Id, ImmutableArray<IcStep> Blocks, IcToolParameters Parameters);

internal sealed record IcToolParameters(
    string Family, string Mode, string? Crc, ImmutableArray<string> ArtifactOrder, long? BOffset);

internal sealed record IcToolArtifact(string Id, IcEndpoint From, string? Basename);

internal sealed record IcFooterInvocation(
    string Id, string Method, string Algorithm, long DigestLength, string DigestEncoding) : IcInvocation(Id);

internal sealed record IcRuleSelection(
    IcFacts Ic, IcRuleBinding Binding, IcLayout Layout, IcRulePlan Plan, IcNaming Naming,
    ImmutableDictionary<string, IcFactValue> Facts)
{
    internal IEnumerable<IcStep> ActiveIntegritySteps => Plan.AllSteps.Where(step =>
        step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, Facts, step.Mark));

    internal IcBindingException Error(IcFileErrorCode code, string? subject)
    {
        return new IcBindingException(new IcFileError(code, Plan.Mark, subject));
    }

    internal IcViewContract? Contract { get; init; }
}

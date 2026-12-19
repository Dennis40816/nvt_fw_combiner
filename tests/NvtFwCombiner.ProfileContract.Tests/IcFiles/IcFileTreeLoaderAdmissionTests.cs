// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks semantic admission using isolated mutations of the declared source tree.</summary>
public sealed class IcFileTreeLoaderAdmissionTests
{
    // No shipped layout declares checks since General Replace retired, so
    // these check-order tests add two synthetic checks to one layout.
    private const string CheckLayout = "id: \"nt51927-ctrlram-fw132-twochip-tp-work-212k\"";
    private const string NoChecks = "    checks: []\n    check-order: []";
    private const string TwoChecks = "    checks:\n" +
        "      -\n        id: \"synthetic-crc-b\"\n" +
        "        stored-at:\n          space: \"output-image\"\n          start: \"0x22C\"\n          end: \"0x230\"\n" +
        "        covers: \"unknown\"\n        algorithm: \"unknown\"\n        reason: \"Synthetic check.\"\n" +
        "      -\n        id: \"synthetic-crc-a\"\n" +
        "        stored-at:\n          space: \"output-image\"\n          start: \"0x23C\"\n          end: \"0x240\"\n" +
        "        covers: \"unknown\"\n        algorithm: \"unknown\"\n        reason: \"Synthetic check.\"";

    /// <summary>Verifies an explicit empty check order cannot omit declared integrity checks.</summary>
    [Fact]
    public void ExplicitEmptyCheckOrderCannotOmitDeclaredChecks()
    {
        IcFileError error = Reject("ic/nt51917.yaml", CheckLayout, NoChecks,
            TwoChecks + "\n    check-order: []", IcFileErrorCode.DanglingReference);

        Assert.Equal("check-order", error.Subject);
    }

    /// <summary>Verifies a check order that names an undeclared check is rejected.</summary>
    [Fact]
    public void DanglingCheckOrderEntryIsRejected()
    {
        IcFileError error = Reject("ic/nt51917.yaml", CheckLayout, NoChecks,
            TwoChecks + "\n    check-order: [\"synthetic-crc-a\", \"missing-check\"]", IcFileErrorCode.DanglingReference);

        Assert.Equal("check-order", error.Subject);
    }

    /// <summary>Verifies the declaration order is kept when check order is omitted.</summary>
    [Fact]
    public void OmittedCheckOrderPreservesDeclarationOrder()
    {
        Assert.Equal<string>(["synthetic-crc-b", "synthetic-crc-a"], LoadedCheckIds(TwoChecks));
    }

    /// <summary>Verifies an explicit check order sets the loaded check order.</summary>
    [Fact]
    public void ExplicitCheckOrderSetsLoadedOrder()
    {
        Assert.Equal<string>(["synthetic-crc-a", "synthetic-crc-b"],
            LoadedCheckIds(TwoChecks + "\n    check-order: [\"synthetic-crc-a\", \"synthetic-crc-b\"]"));
    }

    /// <summary>Verifies loading preserves the declared initialization target address space.</summary>
    [Fact]
    public void InitializeTargetSpaceRemainsTyped()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));

        Assert.Equal("ab-combiner-work",
            catalog.Rules["ab-merge.nt51950"].Plans[
                "ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks"].Pre[0].InitializeTargetSpace);
    }

    /// <summary>Verifies loading preserves overlay endpoints and field reference arrays.</summary>
    [Theory]
    [InlineData("version-info")]
    [InlineData("version-info.dp-a")]
    public void OverlayEndpointAndFieldArraysRemainTyped(string fieldReference)
    {
        IcFileSource[] sources = OverlaySources(fieldReference);

        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
        IcStep step = catalog.Rules["ab-merge.nt51950"].Plans[
            "ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks"].Steps[1];

        Assert.Equal(IcStepKind.Overlay, step.Kind);
        Assert.Equal(2, step.OverlaySources.Length);
        Assert.Equal<string>([fieldReference], step.FromFields);
    }

    /// <summary>Verifies an unknown overlay field or child reference is rejected.</summary>
    [Theory]
    [InlineData("missing-field")]
    [InlineData("version-info.missing-child")]
    public void DanglingOverlayFieldIsRejected(string fieldReference)
    {
        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(OverlaySources(fieldReference)),
            IcFileErrorCode.DanglingReference);

        Assert.Equal(fieldReference, error.Subject);
    }

    private static IcFileSource[] OverlaySources(string fieldReference)
    {
        const string before =
            "kind: \"copy\"\n        id: \"overlay-tpa-into-output\"\n        overlap: \"replace-existing\"\n" +
            "        from:\n          space: \"tp-a-input\"\n" +
            "          region: \"slice-steps-overlay-tpa-into-output-from-tp-a-input\"\n" +
            "        to:\n          space: \"output-image\"\n" +
            "          region: \"slice-steps-overlay-tpa-into-output-to-output-image\"";
        string after =
            "kind: \"overlay\"\n        id: \"overlay-tpa-into-output\"\n        overlap: \"replace-existing\"\n" +
            "        from:\n          -\n            space: \"tp-a-input\"\n" +
            "            region: \"slice-steps-overlay-tpa-into-output-from-tp-a-input\"\n" +
            "          -\n            space: \"tp-a-input\"\n" +
            "            region: \"slice-steps-overlay-tpa-into-output-from-tp-a-input\"\n" +
            "        to:\n          space: \"output-image\"\n" +
            "          region: \"slice-steps-overlay-tpa-into-output-to-output-image\"\n" +
            "        from-fields: [\"" + fieldReference + "\"]";
        return Mutate("rules/ab-merge.nt51950.yaml",
            "id: \"ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks\"", before, after);
    }

    /// <summary>Verifies resolved metadata retains group member ranges and rebinds self address spaces.</summary>
    [Fact]
    public void ResolvedMetadataRetainsGroupMembersAndReboundSelfSpace()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcLocatedField group = Assert.Single(catalog.Ics["ic/nt51950.yaml"].Layouts[
            "nt51950-ab-merge-1024k-ab-merge-banks"].Fields, static field => field.Id == "version-info");
        IcLocator.Group groupLocator = Assert.IsType<IcLocator.Group>(group.Resolved.At);
        IcLocatorMember dpA = Assert.Single(groupLocator.Locations.Where(
            static member => member.Id == "dp-a"));
        IcLocator.Range memberRange = Assert.IsType<IcLocator.Range>(dpA.At);
        IcEndpoint.Absolute memberEndpoint = Assert.IsType<IcEndpoint.Absolute>(memberRange.Endpoint);
        IcLocatedField header = Assert.Single(catalog.Ics["ic/nt51926.yaml"].Layouts[
            "nt51926-standard-merge-256k"].Fields.Where(
            static field => field.Id == "nt51926-normal-tp-flash-header"));
        IcMetadataField child = Assert.Single(header.Resolved.Fields.Where(
            static field => field.Id == "ilm-start-address-in-bin"));
        IcLocator.Range reboundRange = Assert.IsType<IcLocator.Range>(child.At);
        IcEndpoint.Absolute reboundEndpoint = Assert.IsType<IcEndpoint.Absolute>(reboundRange.Endpoint);

        Assert.Equal("dp-ab-input", memberEndpoint.Space);
        Assert.Equal(0x5016L, memberEndpoint.Range.Start);
        Assert.Equal(3L, memberEndpoint.Range.Length);
        Assert.Equal("nt51926-normal-tp-flash-header", reboundEndpoint.Space);
        Assert.Equal(0L, reboundEndpoint.Range.Start);
        Assert.Equal(4L, reboundEndpoint.Range.Length);
    }

    /// <summary>Verifies placed write bounds retain the declared region endpoint and address space.</summary>
    [Fact]
    public void PlacedWriteWithinRegionRemainsTyped()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(catalog.Invocations[
            "nt51950-fw1x-cascade-combiner-for-nt51950-ctrlram-fw1x-cascade-tp-work"]);

        IcEndpoint.Region within = Assert.IsType<IcEndpoint.Region>(invocation.Placement!.Within);

        Assert.Equal("output-image", within.Space);
        Assert.Equal("slice-invocation-nt51950-fw1x-cascade-combiner-placed-write-within-output-image",
            within.RegionId);
        Assert.Equal(0L, within.Offset);
        Assert.Null(within.Length);
    }

    /// <summary>Verifies placed write bounds retain an absolute range and its address space.</summary>
    [Fact]
    public void PlacedWriteWithinAbsoluteRangeRemainsTyped()
    {
        IcFileSource[] sources = Mutate("tools/legacy-combiner.yaml",
            "id: \"nt51950-fw1x-cascade-combiner-for-nt51950-ctrlram-fw1x-cascade-tp-work\"",
            "      within:\n        space: \"output-image\"\n" +
            "        region: \"slice-invocation-nt51950-fw1x-cascade-combiner-placed-write-within-output-image\"",
            "      within:\n        space: \"output-image\"\n" +
            "        start: \"0x0\"\n        end: \"0x40000\"");
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
        IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(catalog.Invocations[
            "nt51950-fw1x-cascade-combiner-for-nt51950-ctrlram-fw1x-cascade-tp-work"]);

        IcEndpoint.Absolute within = Assert.IsType<IcEndpoint.Absolute>(invocation.Placement!.Within);

        Assert.Equal("output-image", within.Space);
        Assert.Equal(0L, within.Range.Start);
        Assert.Equal(0x40000L, within.Range.Length);
    }

    /// <summary>Verifies a missing initialization target address space is rejected.</summary>
    [Fact]
    public void MissingInitializeTargetSpaceIsRejected()
    {
        IcFileError error = Reject("rules/ab-merge.nt51950.yaml", "kind: \"initialize\"",
            "to: \"ab-combiner-work\"", "to: \"missing-work-space\"", IcFileErrorCode.DanglingReference);

        Assert.Equal("ab-combiner-work", error.Subject);
    }

    /// <summary>Verifies an unknown metadata group location member is rejected.</summary>
    [Fact]
    public void UnknownGroupLocationMemberIsRejected()
    {
        IcFileError error = Reject("ic/nt51950.yaml", "id: \"version-info\"", VersionReference,
            ExplicitVersionGroup("missing-member"), IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-member", error.Subject);
    }

    /// <summary>Verifies a missing scalar locator is rejected with its source path and field name.</summary>
    [Fact]
    public void MissingScalarLocatorIsRejected()
    {
        IcFileError error = Reject("definitions/nt51926-normal-tp-fw-header.yaml",
            "id: \"ilm-start-address-in-bin\"",
            "    at:\n      space: \"$self\"\n      start: \"0x0\"\n      end: \"0x4\"\n",
            "", IcFileErrorCode.MissingField);

        Assert.Equal("at", error.Subject);
        Assert.Equal("definitions/nt51926-normal-tp-fw-header.yaml", error.SourcePath);
    }

    /// <summary>Verifies a scalar locator cannot replace a declared group locator.</summary>
    [Fact]
    public void WrongGroupLocatorKindIsRejected()
    {
        IcFileError error = Reject("ic/nt51950.yaml", "id: \"version-info\"", VersionReference,
            "        definition: \"field-version-info-dp-tp\"\n" +
            "        at:\n          space: \"dp-ab-input\"\n          start: \"0x5016\"\n          end: \"0x5019\"",
            IcFileErrorCode.InvalidField);

        Assert.Equal("at", error.Subject);
        Assert.Equal("ic/nt51950.yaml", error.SourcePath);
    }

    /// <summary>Verifies an unknown bank reference is rejected.</summary>
    [Fact]
    public void DanglingBankIsRejected()
    {
        _ = Reject("ic/nt51950.yaml", "bank-processing:", "bank: \"a-bank\"",
            "bank: \"missing-bank\"", IcFileErrorCode.DanglingReference);
    }

    /// <summary>Verifies two banks cannot share one region instance, and an instance cannot hide a region.</summary>
    [Theory]
    [InlineData("a-tp-placement")]
    [InlineData("a-bank")]
    [InlineData("a-tp-code")]
    public void AmbiguousBankRegionInstanceIsRejected(string instance)
    {
        _ = Reject("ic/nt51950.yaml", "banks:", "region-instance: \"b-tp-placement\"",
            $"region-instance: \"{instance}\"", IcFileErrorCode.DanglingReference);
    }

    /// <summary>Verifies an unknown bank processing rule reference is rejected.</summary>
    [Fact]
    public void DanglingBankProcessingRuleIsRejected()
    {
        _ = Reject("ic/nt51950.yaml", "bank-processing:",
            "rule: \"nt51950-ctrlram-replace-fw200-single@nt51950-ctrlram-fw200-single-full-flash\"",
            "rule: \"missing-bank-rule\"", IcFileErrorCode.DanglingReference);
    }

    /// <summary>Verifies an unknown finalizer invocation reference is rejected.</summary>
    [Fact]
    public void DanglingFinalizerIsRejected()
    {
        _ = Reject("ic/nt51950.yaml", "finalize:",
            "finalize: \"nt51950-ab-combiner-for-nt51950-ab-merge-512k-ab-merge-banks\"",
            "finalize: \"missing-finalizer\"", IcFileErrorCode.DanglingReference);
    }

    /// <summary>The layout schema refuses the former recompute property.</summary>
    [Fact]
    public void RecomputeLayoutPropertyIsRejected()
    {
        _ = Reject("ic/nt51926.yaml", "id: \"nt51926-standard-merge-256k\"", "    banks: []",
            "    banks: []\n    recompute:\n      rule: \"old-rule\"\n      run: \"old-run\"", IcFileErrorCode.UnknownField);
    }

    /// <summary>Verifies a placed write marker must use unique matching.</summary>
    [Fact]
    public void NonUniquePlacedMarkerIsRejected()
    {
        _ = Reject("parts/nt51950.facts.yaml", "id: \"nt51950-fwconfig-backup-envelope\"",
            "match: \"unique\"", "match: \"lowest\"", IcFileErrorCode.InvalidField);
    }

    /// <summary>Verifies relocation rejects an encoding other than unsigned 32-bit little endian.</summary>
    [Fact]
    public void RelocationEncodingOtherThanU32LittleEndianIsRejected()
    {
        _ = Reject("rules/ab-merge.nt51929.yaml", "id: \"relocate-tpb-ilm\"",
            "encoding: \"u32le\"", "encoding: \"u32be\"", IcFileErrorCode.DanglingReference);
    }

    /// <summary>Verifies a metadata relation cannot reference an unknown field.</summary>
    [Fact]
    public void DanglingMetadataRelationIsRejected()
    {
        _ = Reject("definitions/firmware-config-general-parameters.yaml",
            "id: \"firmware-version-complement\"",
            "other: \"tp-firmware-version-complement\"",
            "other: \"missing-field\"", IcFileErrorCode.DanglingReference);
    }

    /// <summary>Verifies a metadata relation is rejected when its scope declares no fields.</summary>
    [Fact]
    public void RelationInMetadataScopeWithoutFieldsIsRejected()
    {
        _ = Reject("definitions/field-version-info-empty.yaml", "definition: \"field-version-info-empty\"",
            "fields: []",
            "fields: []\nrelations:\n  -\n    id: \"missing-relation\"\n" +
            "    field: \"missing-first\"\n    other: \"missing-second\"\n" +
            "    relation: \"bitwise-complement\"",
            IcFileErrorCode.DanglingReference);
    }

    /// <summary>Verifies duplicate footer integrity method identifiers are rejected.</summary>
    [Fact]
    public void DuplicateFooterMethodIsRejected()
    {
        _ = Reject("tools/integrity-methods.yaml", "method: \"0x0\"",
            "method: \"0x1\"", "method: \"0x0\"", IcFileErrorCode.DuplicateId);
    }

    /// <summary>Verifies an input count maximum below its minimum is rejected.</summary>
    [Fact]
    public void ReversedInputCountIsRejected()
    {
        _ = Reject("ic/nt51917.yaml", "max-length: \"0x7FFFFFFF\"",
            "min: 1", "min: 2\n          max: 1", IcFileErrorCode.InvalidField);
    }

    /// <summary>Verifies a default outside the declared choices is rejected.</summary>
    [Fact]
    public void InvalidChoiceDefaultIsRejected()
    {
        _ = Reject("rules/ab-replace.nt51929.yaml", "id: \"banks\"",
            "default: \"both\"", "default: \"neither\"", IcFileErrorCode.InvalidField);
    }

    /// <summary>Verifies overlapping variant conditions are rejected.</summary>
    [Fact]
    public void OverlappingVariantCasesAreRejected()
    {
        const string use = "use: \"nt51927-ctrlram-fw132-twochip-tp-work-212k\"";
        const string repeated = use + "\n          -\n            when:\n              -\n" +
            "                fact: \"ic-count\"\n                kind: \"equals\"\n" +
            "                equals: 2\n              -\n" +
            "                fact: \"fields.common-fw-version\"\n                kind: \"interval\"\n" +
            "                at-least: \"1.0.0\"\n              -\n" +
            "                fact: \"reference-base\"\n                kind: \"present\"\n" +
            "            " + use;
        _ = Reject("ic/nt51917.yaml",
            "id: \"nt51917-ctrlram-replace-fw132-twochip@nt51927-ctrlram-fw132-twochip-tp-work-212k\"",
            use, repeated, IcFileErrorCode.InvalidCondition);
    }

    /// <summary>Verifies an interval condition without bounds is rejected.</summary>
    [Fact]
    public void EmptyIntervalConditionIsRejected()
    {
        _ = Reject("ic/nt51917.yaml", "kind: \"interval\"",
            "                at-least: \"1.0.0\"\n", "", IcFileErrorCode.InvalidCondition);
    }

    /// <summary>Verifies an equals condition without a comparison value is rejected.</summary>
    [Fact]
    public void EqualsConditionWithoutValueIsRejected()
    {
        _ = Reject("ic/nt51917.yaml", "kind: \"equals\"",
            "                equals: 2\n", "", IcFileErrorCode.InvalidCondition);
    }

    // The authored files refer to the shared version declaration. The expanded
    // form stays admissible input, so these refusals write it out.
    private const string VersionReference = "        version: \"dp.initial-code\"\n        space: \"dp-ab-input\"";

    private static string ExplicitVersionGroup(string firstMember)
    {
        return "        definition: \"field-version-info-dp-tp\"\n" +
            "        at:\n          kind: \"group\"\n          locations:\n" +
            $"            -\n              id: \"{firstMember}\"\n              at:\n" +
            "                space: \"dp-ab-input\"\n                start: \"0x5016\"\n                end: \"0x5019\"\n" +
            "            -\n              id: \"dp-b\"\n              at:\n" +
            "                space: \"dp-ab-input\"\n                start: \"0x84016\"\n                end: \"0x84019\"";
    }

    private static IcFileError Reject(
        string path, string anchor, string before, string after, IcFileErrorCode expectedCode)
    {
        IcFileSource[] sources = Mutate(path, anchor, before, after);
        return IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), expectedCode);
    }

    private static string[] LoadedCheckIds(string checks)
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(
            Mutate("ic/nt51917.yaml", CheckLayout, NoChecks, checks)));
        return [.. catalog.Ics["ic/nt51917.yaml"].Layouts["nt51927-ctrlram-fw132-twochip-tp-work-212k"].Checks
            .Select(static check => check.Id)];
    }

    private static IcFileSource[] Mutate(string path, string anchor, string before, string after)
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.Snapshot();
        IcFileSource source = Assert.Single(sources, item => item.Path == path);
        int anchorAt = source.Text.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(anchorAt >= 0, $"Expected anchor was absent in {path}.");
        string newline = source.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string needle = before.Replace("\n", newline, StringComparison.Ordinal);
        string replacement = after.Replace("\n", newline, StringComparison.Ordinal);
        int at = source.Text.IndexOf(needle, anchorAt, StringComparison.Ordinal);
        Assert.True(at >= 0, $"Expected source text was absent after {anchor} in {path}.");
        string changed = source.Text[..at] + replacement + source.Text[(at + needle.Length)..];
        sources[Array.IndexOf(sources, source)] = source with { Text = changed };
        return sources;
    }
}

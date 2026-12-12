// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises General declaration lowering through the shared General validation stages.</summary>
public sealed partial class IcRuleGeneralCompilerTests
{
    /// <summary>Preserves the typed capacity, concrete source extent, mapping order and blank bytes.</summary>
    [Fact]
    public void GeneralMergeUsesTypedCapacityAndExplicitSourceSlice()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();
        ExplicitMapping mapping = Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(1, 2));
        IcRuleCompileRequest request = new([new IcResolvedInput("source-1", "source", 4)], [mapping], []);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        CompositionExecutionResult result = Execute(compiled.Plan, new Dictionary<string, byte[]>
        {
            ["source-1"] = [0x10, 0x20, 0x30, 0x40],
        });

        Assert.Equal(ImageInitializationKind.Blank, compiled.Plan.OutputInitialization.Kind);
        Assert.Equal(4, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(7, Assert.Single(compiled.Plan.OrderedOperations).Sequence);
        Assert.Equal(4, Assert.Single(compiled.Plan.AddressSpaces,
            static space => space.AddressSpaceId == "source-1").Length);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([0, 0x20, 0x30, 0], result.OutputBytes.ToArray());
    }

    /// <summary>Rejects a target beyond the explicit logical output.</summary>
    [Fact]
    public void GeneralMergeRejectsTargetOutsideTypedCapacity()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();
        ExplicitMapping mapping = Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(3, 2));

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 4)], [mapping], [])),
            IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.logical.target-out-of-bounds", error.Subject);
    }

    /// <summary>Rejects an absent or untyped output capacity at the selector boundary.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeneralMergeRequiresTypedOutputCapacity(bool wrongKind)
    {
        IcRuleCatalog catalog = Catalog();
        ImmutableDictionary<string, IcFactValue> facts = wrongKind
            ? ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.requested-output-length", IcFactValue.Integer(4))
            : [];

        _ = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", "general-merge", facts),
            wrongKind ? IcFileErrorCode.InvalidField : IcFileErrorCode.MissingFact);
    }

    /// <summary>Rejects mappings with a source slice outside its concrete binding.</summary>
    [Fact]
    public void GeneralMergeRejectsSourceOutsideConcreteBinding()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 2)],
                [Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))], [])), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.logical.source-out-of-bounds", error.Subject);
    }

    /// <summary>Clones the immutable reference and applies only the admitted DP slice.</summary>
    [Fact]
    public void GeneralReplaceClonesReferenceAndLowersAdmittedDpMapping()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Replace();
        IcRuleCompileRequest request = ReplaceRequest(Mapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(1, 2)));

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        byte[] reference = [0xA0, 0xA1, 0xA2, 0xA3];
        CompositionExecutionResult result = Execute(compiled.Plan, new Dictionary<string, byte[]>
        {
            ["reference"] = reference,
            ["source-1"] = [0x10, 0x20, 0x30, 0x40],
        });

        Assert.Equal(ImageInitializationKind.Reference, compiled.Plan.OutputInitialization.Kind);
        Assert.Equal("reference", compiled.Plan.OutputInitialization.ReferenceSpaceId);
        Assert.Equal(CompositionOperationKind.ReplaceRange, Assert.Single(compiled.Plan.OrderedOperations).Kind);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([0xA0, 0x20, 0x30, 0xA3], result.OutputBytes.ToArray());
        Assert.Equal<byte>([0xA0, 0xA1, 0xA2, 0xA3], reference);
    }

    /// <summary>Retains protected-region denial even when the General declaration requests warnings.</summary>
    [Fact]
    public void GeneralReplaceCannotRelaxProtectedRegion()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Replace();
        IcRegion root = selection.Layout.Regions["flash-image"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(root.Id, root with { Access = "hidden" }),
            },
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            ReplaceRequest(Mapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(1, 2)))), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.plan.region-access-denied", error.Subject);
    }

    /// <summary>Preserves writes adjacent to a protected child under the same parent grant.</summary>
    [Fact]
    public void GeneralReplaceAllowsAdjacentUnprotectedChild()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = ReplaceWithProtectedChild();
        ExplicitMapping mapping = Mapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(2, 2));

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, ReplaceRequest(mapping)));

        Assert.Equal(mapping.TargetRange, Assert.Single(compiled.Plan.OrderedOperations).TargetRange);
    }

    /// <summary>Retains the existing refusal to write TP bytes without an approved refresh stage.</summary>
    [Fact]
    public void GeneralReplaceCannotWriteTpWithoutRefreshStage()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Replace();
        IcRegion root = selection.Layout.Regions["flash-image"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(root.Id, root with { Owner = "tp", Kind = "ctrlram" }),
            },
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            ReplaceRequest(Mapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(1, 2)))), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.runtime-reference-replace.processor-required", error.Subject);
    }

    /// <summary>Rejects an unmapped concrete source instead of silently ignoring it.</summary>
    [Fact]
    public void GeneralMergeRequiresEverySourceToBeMapped()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 4),
                new IcResolvedInput("unused", "source", 4)],
                [Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(1, 2))], [])), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.logical.mapping-invalid", error.Subject);
    }

    /// <summary>Fails closed instead of dropping an unsupported declared source normalization.</summary>
    [Fact]
    public void GeneralMergeRejectsUnsupportedSourceNormalization()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();
        IcInput source = selection.Layout.Inputs["source"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Inputs = selection.Layout.Inputs.SetItem(source.Id, source with { Sizes = [2], TooLong = "truncate-warning" }),
            },
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 4)],
                [Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(1, 2))], [])), IcFileErrorCode.UnsupportedPlan);

        Assert.Equal("general-source-normalization", error.Subject);
    }

    /// <summary>Retains the shared mapping sequence uniqueness check.</summary>
    [Fact]
    public void GeneralMergeRejectsDuplicateMappingSequence()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();
        ExplicitMapping first = Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
        ExplicitMapping second = new("second", first.Sequence, first.OperationKind, first.SourceBindingId,
            first.SourceRange, first.TargetSpaceId, new ByteRange(2, 2), first.OverlapPolicy, 1, first.Reason);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 4)], [first, second], [])), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.logical.mapping-invalid", error.Subject);
    }

    /// <summary>Retains overlap rejection after lowering explicit mappings to shared operations.</summary>
    [Fact]
    public void GeneralMergeRejectsOverlappingMappings()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Merge();
        ExplicitMapping first = Mapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
        ExplicitMapping second = new("second", first.Sequence + 1, first.OperationKind, first.SourceBindingId,
            first.SourceRange, first.TargetSpaceId, new ByteRange(1, 2), first.OverlapPolicy, 1, first.Reason);

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 4)], [first, second], [])), IcFileErrorCode.InvalidCompilation);
    }

    /// <summary>General Merge reports path syntax after expanding the compiled member token.</summary>
    [Fact]
    public void GeneralNamingReportsFolderInOutputTemplate()
    {
        (_, IcRuleSelection selection) = Merge();
        IcNaming naming = selection.Naming with { Template = "release/{ic}-general-merge.bin" };

        IcFileError error = IcFileAssertions.Failure(
            IcContractProjector.ProjectNaming(selection with { Naming = naming }, "NT51926"),
            IcFileErrorCode.InvalidCompilation);

        Assert.Equal("CompiledOutputNamingRequirement", error.Subject);
        Assert.Equal("Output file-name templates must not contain path or control syntax. (Parameter 'fileNameTemplate')",
            error.RelatedSubject);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) Merge()
    {
        IcRuleCatalog catalog = Catalog();
        return (catalog, IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51926", "general-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.requested-output-length", IcFactValue.String("0x4")).Add("ic-count", IcFactValue.Integer(1)))));
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) Replace()
    {
        (IcRuleCatalog catalog, IcRuleSelection merge) = Merge();
        IcRulePlan plan = catalog.Rules["general-replace"].Plans["general-replace-for-nt51926-general-replace-full-flash-256k"];
        SourceMark mark = merge.Plan.Mark;
        // Synthetic declaration: no imported facts or production policy are changed.
        IcRegion root = new("flash-image", "flash", new ByteRange(0, 4), "code", "dp", null, "explicit", 1, "map", mark);
        IcInput reference = new("reference-base", "reference", true, [4], null, null, "reject", null, "reject", 1, 1, []);
        IcLayout layout = merge.Layout with
        {
            Size = new IcExtent(4, null, null),
            Regions = ImmutableDictionary<string, IcRegion>.Empty.Add(root.Id, root),
            Inputs = merge.Layout.Inputs.Add(reference.Id, reference),
        };
        return (catalog, merge with { Plan = plan, Layout = layout });
    }

    private static IcRuleCatalog Catalog()
    {
        return IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) ReplaceWithProtectedChild()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = Replace();
        IcRegion prefix = new("prefix", "flash", new ByteRange(0, 1), "data", "dp",
            "flash-image", "explicit", 1, "map", selection.Layout.Mark);
        IcRegion child = prefix with { Id = "protected-child", Range = new ByteRange(1, 1), Access = "hidden" };
        IcRegion suffix = prefix with { Id = "suffix", Range = new ByteRange(2, 2) };
        ImmutableDictionary<string, IcRegion> regions = selection.Layout.Regions.Add(prefix.Id, prefix).Add(child.Id, child).Add(suffix.Id, suffix);
        IcLayout layout = selection.Layout with
        {
            Regions = regions,
            RegionIssues = RegionChecks.Check(selection.Layout.Id, 4, [.. regions.Values.Select(static region =>
                new ResolvedRegion(region.Id, region.Range, region.Parent, region.Mark))]),
        };
        return (catalog, selection with { Layout = layout });
    }

    private static IcRuleCompileRequest ReplaceRequest(ExplicitMapping mapping)
    {
        return new IcRuleCompileRequest([new IcResolvedInput("reference", "reference-base", 4),
            new IcResolvedInput("source-1", "source", 4)], [mapping], []);
    }

    private static ExplicitMapping Mapping(ExplicitMappingOperationKind kind, ByteRange target)
    {
        return new ExplicitMapping("general-map", 7, kind, "source-1", new ByteRange(1, 2),
            CompositionAddressSpaceIds.OutputImage, target, OverlapPolicy.Reject, 1, "Synthetic General mapping");
    }

    private static CompositionExecutionResult Execute(CompositionPlan plan, Dictionary<string, byte[]> inputs)
    {
        return CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
    }
}

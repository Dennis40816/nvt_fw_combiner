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
        Assert.Equal<byte>([0xFF, 0x20, 0x30, 0xFF], result.OutputBytes.ToArray());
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

        _ = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", "customized-merge", facts),
            wrongKind ? IcFileErrorCode.InvalidField : IcFileErrorCode.MissingFact);
    }

    /// <summary>Checks both inclusive capacity limits and their immediate neighbours before compilation.</summary>
    [Theory]
    [InlineData("0x0", false)]
    [InlineData("0x1", true)]
    [InlineData("0x7FFFFFFF", true)]
    [InlineData("0x80000000", false)]
    public void GeneralMergeSelectsOnlyLengthsWithinInclusiveLimits(string length, bool accepted)
    {
        ArgumentNullException.ThrowIfNull(length);
        const string key = "setting.requested-output-length";
        IcFactValue value = IcFactValue.String(length);
        IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(Catalog(), "NT51926", "customized-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(1)).Add(key, value));

        if (accepted)
        {
            Assert.Equal(value, IcFileAssertions.Success(result).Facts[key]);
        }
        else
        {
            Assert.Equal(key, IcFileAssertions.Failure(result, IcFileErrorCode.InvalidField).Subject);
        }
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

    /// <summary>Customized Merge reports path syntax after expanding the compiled member token.</summary>
    [Fact]
    public void GeneralNamingReportsFolderInOutputTemplate()
    {
        (_, IcRuleSelection selection) = Merge();
        IcNaming naming = selection.Naming with { Template = "release/{ic}-customized-merge.bin" };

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
        return (catalog, IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51926", "customized-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.requested-output-length", IcFactValue.String("0x4")).Add("ic-count", IcFactValue.Integer(1)))));
    }

    private static IcRuleCatalog Catalog()
    {
        return IcRuleBankTestSupport.Catalog();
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

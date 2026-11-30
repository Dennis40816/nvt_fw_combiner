// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards the complete-value comparison used by IC contract characterization.</summary>
public sealed class IcContractProjectionComparerTests
{
    /// <summary>Mutations cover every projected property class and collection shape.</summary>
    private static (object Expected, object Actual, string Path)[] ChangedContractValues =>
    [
        (Slot(required: true), Slot(required: false), "contract.Required"),
        (Slot(), Slot(id: "other"), "contract.SlotId"),
        (Slot(), Slot(role: "other"), "contract.Role"),
        (Slot(), Slot(extension: ".img"), "contract.AcceptedExtensions[0]"),
        (Slot(), Slot(cardinality: CompiledInputSlotCardinality.OneOrMore), "contract.Cardinality"),
        (new CompiledExactBytesInputLengthRequirement(2), new CompiledExactBytesInputLengthRequirement(3), "contract.Bytes"),
        (new CompiledBoundedInputLengthRequirement(1, 8), new CompiledBoundedInputLengthRequirement(1, 9), "contract.MaximumBytes"),
        (new CompiledSourceViewCoverageInputLengthRequirement([8], "OUTER_WARNING"),
          new CompiledSourceViewCoverageInputLengthRequirement([9], "OUTER_WARNING"), "contract.ExpectedOuterLengths[0]"),
        (new CompiledNoInputNormalization(), new CompiledPadShorterInputNormalization(0, "evidence"), "contract.$type"),
        (new CompiledPadShorterInputNormalization(0, "evidence"), new CompiledPadShorterInputNormalization(255, "evidence"), "contract.FillByte"),
        (new CompiledTruncateCtrlRamInputNormalization("TRUNCATE_WARNING", "first"),
          new CompiledTruncateCtrlRamInputNormalization("TRUNCATE_WARNING", "second"), "contract.EvidenceRef"),
        (new CompiledInputSpaceBinding("first", "slot", CompiledInputInstancePolicy.Singleton),
          new CompiledInputSpaceBinding("second", "slot", CompiledInputInstancePolicy.Singleton), "contract.AddressSpaceId"),
        (Access("first"), Access("second"), "contract.Requirements[0].Reason"),
        (new CompiledResolvedPhysicalView("view", "output", new ByteRange(0, 1), [Region()]),
          new CompiledResolvedPhysicalView("other", "output", new ByteRange(0, 1), [Region()]), "contract.ViewId"),
        (Naming("first.bin"), Naming("second.bin"), "contract.FileNameTemplate"),
        (Naming("first.bin"), Naming("first.bin", true), "contract.AllowOverride"),
        (Token("first"), Token("second"), "contract.MetadataBindingId"),
        (Geometry("flash"), Geometry("other"), "contract.AddressSpaceId"),
        (new CompositionContextFacts(V2CompilationContextKind.ResolvedMap, "mode"),
          new CompositionContextFacts(V2CompilationContextKind.LogicalOutput, "mode"), "contract.Kind"),
        (new CompositionContextFacts(V2CompilationContextKind.ResolvedMap, "first"),
          new CompositionContextFacts(V2CompilationContextKind.ResolvedMap, "second"), "contract.ModeId"),
        (new CompiledInputContract([Slot()], [Binding()]),
          new CompiledInputContract([Slot()], [Binding()], [Group()]), "contract.SelectionGroups.Count"),
    ];

    /// <summary>A mutation reports the first exact member path rather than only unequal object identities.</summary>
    [Fact]
    public void StructuralComparisonRejectsChangedPropertyClass()
    {
        Assert.All(ChangedContractValues, static row =>
        {
            PlanDifference difference = Assert.IsType<PlanDifference>(
                IcContractStructuralComparer.FirstDifference(row.Expected, row.Actual, "contract"));

            Assert.Equal(row.Path, difference.Path);
        });
    }

    /// <summary>Separately constructed complete values compare equal.</summary>
    [Fact]
    public void StructuralComparisonAcceptsEqualCompleteValues()
    {
        CompiledInputContract expected = new([Slot()], [Binding()], [Group()]);
        CompiledInputContract actual = new([Slot()], [Binding()], [Group()]);

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "InputContract"));
    }

    /// <summary>Null is distinct from an empty collection.</summary>
    [Fact]
    public void StructuralComparisonDoesNotTreatMissingAsEmpty()
    {
        string[] empty = [];
        PlanDifference difference = Assert.IsType<PlanDifference>(
            IcContractStructuralComparer.FirstDifference(null, empty, "contract"));

        Assert.Equal("contract", difference.Path);
    }

    /// <summary>A neutral graph rejects an overrun using the same Domain graph owner as product maps.</summary>
    [Fact]
    public void NeutralMemoryGeometryRejectsOutOfCapacityRegion()
    {
        _ = Assert.Throws<ArgumentException>(() => new FirmwareMapGeometry("flash", 1, [Region()]));
    }

    /// <summary>Collection elements are compared even when their container type is unchanged.</summary>
    [Fact]
    public void StructuralComparisonRejectsChangedCollectionElement()
    {
        int[] expected = [1, 2];
        int[] actual = [1, 3];

        PlanDifference difference = Assert.IsType<PlanDifference>(
            IcContractStructuralComparer.FirstDifference(expected, actual, "contract"));

        Assert.Equal("contract[1]", difference.Path);
    }

    /// <summary>Extra bytes or entries cannot disappear from a collection comparison.</summary>
    [Fact]
    public void StructuralComparisonRejectsChangedCollectionCount()
    {
        int[] expected = [1];
        int[] actual = [1, 2];

        PlanDifference difference = Assert.IsType<PlanDifference>(
            IcContractStructuralComparer.FirstDifference(expected, actual, "contract"));

        Assert.Equal("contract.Count", difference.Path);
    }

    /// <summary>Mappings compare complete values by key rather than insertion order.</summary>
    [Fact]
    public void StructuralComparisonIgnoresDictionaryInsertionOrder()
    {
        Dictionary<string, string> expected = new(StringComparer.Ordinal) { ["a"] = "first", ["b"] = "second" };
        Dictionary<string, string> actual = new(StringComparer.Ordinal) { ["b"] = "second", ["a"] = "first" };

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "contract"));
    }

    /// <summary>A changed mapping value identifies its exact key.</summary>
    [Fact]
    public void StructuralComparisonRejectsChangedDictionaryValue()
    {
        Dictionary<string, string> expected = new(StringComparer.Ordinal) { ["slot"] = "first" };
        Dictionary<string, string> actual = new(StringComparer.Ordinal) { ["slot"] = "second" };

        PlanDifference difference = Assert.IsType<PlanDifference>(
            IcContractStructuralComparer.FirstDifference(expected, actual, "contract"));

        Assert.Equal("contract[slot]", difference.Path);
    }

    private static CompiledInputSlotRequirement Slot(string id = "slot", string role = "source", bool required = true,
        string extension = ".bin", CompiledInputSlotCardinality cardinality = CompiledInputSlotCardinality.ExactlyOne)
    {
        CompiledBoundedInputLengthRequirement length = new(1, 8);
        CompositionInputSlotDefinition definition = new(id, role, CompiledInputArtifactClass.Auxiliary,
            required, cardinality, [extension], length, new CompiledNoInputNormalization());
        return new CompiledInputSlotRequirement(definition, length);
    }

    private static CompiledInputSpaceBinding Binding()
    {
        return new CompiledInputSpaceBinding("source", "slot", CompiledInputInstancePolicy.Singleton);
    }

    private static CompiledInputSelectionGroup Group()
    {
        return new CompiledInputSelectionGroup(new InputSelectionGroupDefinition("group", ["slot"], 0, 1),
            ["slot"], [], 1);
    }

    private static FirmwareRegion Region()
    {
        return new FirmwareRegion("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
            new ByteRange(0, 2), FirmwareWriteConstraint.ExplicitRange);
    }

    private static FirmwareMapGeometry Geometry(string space)
    {
        return new FirmwareMapGeometry(space, 2, [Region()]);
    }

    private static CompiledRegionAccessContract Access(string reason)
    {
        return new CompiledRegionAccessContract(
            [new CompiledRegionAccessRequirement("root", RegionAccessKind.ExplicitRange, reason, [], [Region()])], []);
    }

    private static CompiledOutputNamingRequirement Naming(string template, bool allowOverride = false)
    {
        return new CompiledOutputNamingRequirement(template, allowOverride, CompiledOutputInvalidCharacterPolicy.Reject, []);
    }

    private static CompiledOutputTokenRequirement Token(string binding)
    {
        return new CompiledOutputTokenRequirement("dp-version", CompiledOutputTokenSourceKind.DpcmiVersion, binding,
            CompiledOutputTokenMissingPolicy.UsePlaceholder, "xxxx", "dp-input");
    }
}

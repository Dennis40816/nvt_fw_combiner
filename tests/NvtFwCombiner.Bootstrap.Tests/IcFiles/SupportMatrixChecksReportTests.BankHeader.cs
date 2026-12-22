using System.Buffers.Binary;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins native AB reference admission independently of matching bank address fields.</summary>
public sealed partial class SupportMatrixChecksReportTests
{
    /// <summary>Unsafe native count or FWConfig pointers fail compilation before a plan can reach a tool.</summary>
    [Theory]
    [InlineData(0x702B, 0U, 1)]
    [InlineData(0x702B, 2U, 1)]
    [InlineData(0x4702B, 0U, 1)]
    [InlineData(0x4702B, 2U, 1)]
    [InlineData(0x7038, 0x3FFFFU, 4)]
    [InlineData(0x47038, 0x3FFFFU, 4)]
    [InlineData(0x7038, 0x1F204U, 4)]
    [InlineData(0x47038, 0x5F200U, 4)]
    public void UnsafeNativeHeaderFailsBeforeAnyTool(int offset, uint value, int width)
    {
        IcRuleCatalog catalog = products.Catalog;
        IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, static row =>
            row.Publication.Axes.IcId == "NT51929" &&
            row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.Publication.Axes.IcCountVariant == "1-ic" &&
            row.Publication.Axes.MapVariant == "nt51929-ab-merge-512k");
        IcCatalogSelectionDeclaration seed = Assert.Single(route.Publication.Selections);
        IcRuleSelection selection = IcDocument.Value(IcRuleSelector.Select(catalog, "NT51929", seed.BindingId, seed.Facts));
        CapabilityRouteIdentity identity = new("NT51929", ExperienceIds.CtrlRamReplace, "1-ic", "nt51929-ab-merge-512k");
        TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", topology);
        uint fwConfigSource = checked((uint)local.Layout.Regions["fw-config-source"].Range.Start);
        uint diffStart = checked((uint)(local.Layout.Regions["fw-config-backup"].Range.Start - 0x1000));
        byte[] bytes = new byte[0x80000];
        foreach (int bank in new[] { 0, 0x40000 })
        {
            bytes[bank + 0x702B] = 1;
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x7038, 4), fwConfigSource);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x7164, 4), checked((uint)(bank + 0x7200)));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x7168, 4), checked((uint)(bank + 0x8000)));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bank + 0x716C, 4), checked((uint)bank + diffStart));
        }

        IcBankReplaceCompileRequest request = PrepareBanks(catalog, identity, selection, bytes);
        IcCompiledRulePlan control = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, selection, request)).Value;
        Assert.Contains(control.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);

        if (width == 1)
        {
            bytes[offset] = checked((byte)value);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, width), value);
        }

        foreach (int field in new[] { 0x7164, 0x7168, 0x716C })
        {
            uint a = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(field, 4));
            uint b = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x40000 + field, 4));
            Assert.Equal(a + 0x40000U, b);
        }
        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(
            catalog, selection, request with { Reference = new FirmwareArtifactPayload("reference-base", bytes) })).Error;
        Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
        int bankBase = offset < 0x40000 ? 0 : 0x40000;
        string expected = width == 1
            ? $"AB native IC count mismatch: bank=0x{bankBase:X}, read={value}, expected=1."
            : $"AB FWConfig source mismatch: bank=0x{bankBase:X}, read=0x{value:X}, expected=0x{fwConfigSource:X}, length=0x1000.";
        Assert.Equal(expected, error.Subject);
    }
}

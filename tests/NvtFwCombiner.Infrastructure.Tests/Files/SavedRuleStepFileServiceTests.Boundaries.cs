// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Canonical range geometry and binder diagnostics stay observable at the editor port.</summary>
public sealed partial class SavedRuleStepFileServiceTests
{
    /// <summary>Absolute UI addresses become offsets relative to a nonzero canonical region start.</summary>
    [Fact]
    public void NonzeroRegionStartIsSubtractedFromEditedAddress()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        IcLayout layout = ShiftedLayout();
        ISavedRuleFileService service = fixture.Create(workspace, layout);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        RuleRunStep changed = rows.Steps[0] with
        {
            OutputRange = new FirmwareAddressedRange("output-image", new ByteRange(288, 8)),
        };

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows with { Steps = [changed] }).FileResult);

        Assert.Equal(new FirmwareAddressedRange("output-image", new ByteRange(256, 16)), rows.Steps[0].OutputRange);
        Assert.Equal(changed.OutputRange, Rows(service, edited).Steps[0].OutputRange);
        Assert.Contains("offset: \"0x20\"", edited.Document.CanonicalText, StringComparison.Ordinal);
    }

    /// <summary>A requested half-open range below the canonical region start is refused.</summary>
    [Fact]
    public void RangeBelowNonzeroRegionStartIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace, ShiftedLayout());
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleStepEditResult result = service.EditSteps(session, rows with
        {
            Steps = [rows.Steps[0] with { OutputRange = new FirmwareAddressedRange("output-image", new ByteRange(248, 4)) }],
        });

        AssertIssue(result, "$.steps[0].to", "saved-rule.step.InvalidRange");
        Assert.Equal(new RuleValue.Text("$.steps[0].to"), result.Issues[0].Message.Arguments["field"]);
        Assert.Equal(new RuleValue.Text("RegionOutsideParent"), result.Issues[0].Message.Arguments["detail"]);
    }

    /// <summary>Resolving an omitted endpoint length does not persist a new explicit length on an unchanged edit.</summary>
    [Fact]
    public void OmittedLengthPreservesCompleteCanonicalBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace, ShiftedLayout());
        string text = SavedRuleStepFixture.Document(1).Replace("      length: \"0x10\"\n", string.Empty, StringComparison.Ordinal);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(text));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);

        Assert.Equal(new FirmwareAddressedRange("output-image", new ByteRange(256, 16128)), rows.Steps[0].OutputRange);
        Assert.Equal(Encoding.UTF8.GetBytes(session.Document.CanonicalText), Encoding.UTF8.GetBytes(edited.Document.CanonicalText));
        Assert.DoesNotContain("length:", edited.Document.CanonicalText, StringComparison.Ordinal);
    }

    /// <summary>Unknown integrity blocks both projection and editing without being interpreted as none.</summary>
    [Fact]
    public void UnknownIntegrityRefusesStepEditing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        IcLayout layout = fixture.Catalog.Ics["ic/demo.yaml"].Layouts["flash"];
        ISavedRuleFileService service = fixture.Create(workspace, layout with
        {
            Integrity = [new IcIntegrity("unresolved", null, "unknown", "No definition supplied.", [], [])],
        });
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));

        SavedRuleStepEditResult result = service.EditSteps(session, new SavedRuleStepProjection.Ready([], [], []));

        AssertIssue(result, "$.layout", "saved-rule.step.UnknownIntegrity");
        _ = Assert.IsType<SavedRuleStepProjection.Refused>(service.ReadSteps(session));
    }

    /// <summary>A transform retains its input endpoint and scalar settings while editing both named ranges.</summary>
    [Fact]
    public void TransformFromEndpointRoundTripsAndEdits()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string text = SavedRuleStepFixture.Document(1)
            .Replace("kind: \"fill\"", "kind: \"transform\"", StringComparison.Ordinal)
            .Replace("    fill: \"0xff\"", "    from:\n      space: \"output-image\"\n      region: \"flash\"\n" +
                "      offset: \"0x0\"\n      length: \"0x4\"\n    addend: -1\n    encoding: \"u32le\"", StringComparison.Ordinal);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(text));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        SavedRuleFileSession unchanged = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);
        RuleRunStep changed = rows.Steps[0] with
        {
            InputRange = new FirmwareAddressedRange("output-image", new ByteRange(32, 4)),
            OutputRange = new FirmwareAddressedRange("output-image", new ByteRange(64, 4)),
        };

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows with { Steps = [changed] }).FileResult);
        RuleRunStep actual = Rows(service, edited).Steps[0];

        Assert.Equal(RuleRunStepKind.Transform, rows.Steps[0].Kind);
        Assert.Equal(new FirmwareAddressedRange("output-image", new ByteRange(0, 4)), rows.Steps[0].InputRange);
        Assert.Equal(session.Document.CanonicalText, unchanged.Document.CanonicalText);
        Assert.Equal(changed, actual with { Handle = changed.Handle });
        Assert.Contains("addend: -1", edited.Document.CanonicalText, StringComparison.Ordinal);
        Assert.Contains("encoding: \"u32le\"", edited.Document.CanonicalText, StringComparison.Ordinal);
    }

    /// <summary>Missing invocation diagnostics identify run rather than the row kind.</summary>
    [Fact]
    public void MissingInvocationNamesTheRunField()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string text = SavedRuleStepFixture.Document(0).Replace("steps: []",
            "steps:\n  -\n    kind: \"integrity\"\n    run: \"missing\"", StringComparison.Ordinal);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(text));

        SavedRuleStepEditResult result = service.EditSteps(session, new SavedRuleStepProjection.Ready([], [], []));

        AssertIssue(result, "$.steps[0].run", "saved-rule.step.MissingInvocation");
    }

    /// <summary>Root reference and value diagnostics retain the actual erroneous field.</summary>
    [Theory]
    [InlineData("ic", "$.ic", "MissingIc")]
    [InlineData("base", "$.base", "MissingRule")]
    [InlineData("layout", "$.layout", "MissingLayout")]
    [InlineData("setting-id", "$.settings[0].id", "MissingSetting")]
    [InlineData("setting-value", "$.settings[0].value", "InvalidField")]
    [InlineData("input", "$.inputs[0].id", "MissingInput")]
    public void BindingDiagnosticNamesItsOwnField(string field, string path, string code)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string original = SavedRuleStepFixture.Document(1);
        string text = field switch
        {
            "ic" => original.Replace("ic: \"DEMO-IC\"", "ic: \"missing\"", StringComparison.Ordinal),
            "base" => original.Replace("base: \"merge-demo\"", "base: \"missing\"", StringComparison.Ordinal),
            "layout" => original.Replace("layout: \"flash\"", "layout: \"missing\"", StringComparison.Ordinal),
            "setting-id" => original + "settings:\n  -\n    id: \"missing\"\n    value: true\n",
            "setting-value" => original + "settings:\n  -\n    id: \"enable-patch\"\n    value: \"wrong-kind\"\n",
            "input" => original.Replace("inputs: []", "inputs:\n  -\n    id: \"missing\"\n    file: \"input.bin\"", StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(text));

        SavedRuleStepEditResult result = service.EditSteps(session, new SavedRuleStepProjection.Ready([], [], []));

        AssertIssue(result, path, "saved-rule.step." + code);
    }

    private IcLayout ShiftedLayout()
    {
        IcLayout layout = fixture.Catalog.Ics["ic/demo.yaml"].Layouts["flash"];
        IcRegion region = layout.Regions["flash"];
        return layout with { Regions = layout.Regions.SetItem(region.Id, region with { Range = new ByteRange(256, 16128) }) };
    }
}

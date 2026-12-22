// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks typed source syntax and retained input checks without changing a published declaration.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>A source with only a space uses the complete captured file.</summary>
    [Fact]
    public void OmittedParticipationRangeBindsWholeInput()
    {
        YamlNode node = IcFileAssertions.Success(RestrictedYamlReader.Read("""
            kind: "overlay"
            id: "merge"
            from:
              -
                space: "first"
              -
                space: "second"
                region: "window"
            to:
              space: "output-image"
              region: "root"
            from-fields: []
            overlap: "reject"
            """));

        IcStep step = IcRuleBinder.Step(node);

        Assert.Equal("first", Assert.IsType<IcEndpoint.WholeInput>(step.OverlaySources[0]).Space);
        Assert.Equal("window", Assert.IsType<IcEndpoint.Region>(step.OverlaySources[1]).RegionId);
    }

    /// <summary>The initializer retains a typed request for the longest captured file.</summary>
    [Fact]
    public void LongestInputInitializerIsTyped()
    {
        YamlNode node = IcFileAssertions.Success(RestrictedYamlReader.Read("""
            kind: "blank"
            fill: "0xFF"
            length:
              inputs: "longest"
            """));

        IcInitial initial = IcRuleBinder.Initial(node);

        Assert.True(initial.Length?.LongestInputLength);
        Assert.Equal<byte?>(0xFF, initial.Fill);
    }

    /// <summary>A selected whole input keeps its fixed-window uniform check and length advisory.</summary>
    [Fact]
    public void WholeInputKeepsFixedWindowUniformCheckAndLengthWarning()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 24]);
        selection = selection with
        {
            Plan = selection.Plan with
            {
                Pre = [new IcStep(IcStepKind.CheckNonUniform, "uniform", new IcWhen([]), null, selection.Plan.Mark)
                {
                    From = new IcEndpoint.Absolute("source-1", new ByteRange(4, 4), selection.Plan.Mark),
                    Diagnostic = "SYNTHETIC_UNIFORM_WARNING",
                }],
            },
        };
        IcCompiledRulePlan compiled = Compile(selection, request);
        CompiledUniformInputRangeValidation check = Assert.IsType<CompiledUniformInputRangeValidation>(Assert.Single(compiled.Validations));
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(Inputs(request)));

        Assert.Equal("SYNTHETIC_UNIFORM_WARNING", check.IssueCode);
        Assert.Equal(CompiledValidationSeverity.Warning, check.Severity);
        Assert.Equal([new ByteRange(4, 4)], check.Ranges);
        Assert.Contains(result.Issues, static item => item.OperationId == "source-1" &&
            item.Code == CompositionIssueCodes.InputAddressSpaceLengthUnexpected);
    }

    /// <summary>Captured bytes cannot silently change length after whole-input compilation.</summary>
    [Fact]
    public void WholeInputCaptureLengthCannotDrift()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 24]);
        Dictionary<string, byte[]> inputs = Inputs(request);
        inputs["source-1"] = new byte[25];

        CompositionExecutionResult result = CompositionEngine.Execute(Compile(selection, request).Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Contains(result.Issues, static issue => issue.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
    }

    /// <summary>A longest-input initializer does not require an advisory source-envelope declaration.</summary>
    [Fact]
    public void WholeInputOverlayWithoutSourceEnvelopeRetainsItsDeclaredGeometry()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 24]);
        selection = selection with
        {
            Layout = selection.Layout with { SourceEnvelope = null },
        };

        IcCompiledRulePlan compiled = Compile(selection, request);

        Assert.Equal(24, compiled.Plan.OutputInitialization.Capacity);
        Assert.Null(compiled.SourceEnvelope);
        Assert.Equal(16, Assert.Single(compiled.Plan.AddressSpaces, static space => space.AddressSpaceId == "source-0").Length);
    }

}

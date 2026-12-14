// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps projection and admission definitions under their existing semantic owners.</summary>
public sealed partial class RetirementBoundaryTests
{
    /// <summary>Moved admissions have one definition at their owner and none in either compiler.</summary>
    [Theory]
    [InlineData("ValidateRuntimeReferenceRequest", "IcFiles/IcContractProjector.RuntimeAdmission.cs")]
    [InlineData("ProjectReferenceAdmissionAccess", "IcFiles/IcContractProjector.RuntimeAdmission.cs")]
    [InlineData("ProjectPostbuildAdmissionProcessor", "IcFiles/IcContractProjector.RuntimeAdmission.cs")]
    [InlineData("SourceEnvelopeViewIssues", "IcFiles/IcContractProjector.SourceEnvelope.cs")]
    [InlineData("ValidateRuntimeReferenceReplaceSourceRange", "V2/V2RuntimeReferenceAdmission.cs")]
    [InlineData("AbNativeCountMismatch", "Composition/BankReferenceAdmission.cs")]
    [InlineData("ReadAbNativeCounts", "Composition/BankReferenceAdmission.cs")]
    [InlineData("ValidateV2LocalBankPlan", "V2/V2BankReferenceAdmission.cs")]
    public void MovedAdmissionDefinitionsCannotReturnToCompilers(string method, string owner)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(owner);
        string directory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Profiles");
        string[] paths = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        string source = string.Join('\n', paths.Select(File.ReadAllText));
        string compilers = string.Join('\n', paths.Where(path =>
            Path.GetFileName(path).StartsWith("IcRuleCompiler.", StringComparison.Ordinal) ||
            Path.GetFileName(path).StartsWith("V2CompositionPlanCompiler.", StringComparison.Ordinal)).Select(File.ReadAllText));

        Assert.Equal(1, CountFirmwareVersionDefinitions(source, method));
        Assert.Equal(1, CountFirmwareVersionDefinitions(ReadText("src/NvtFwCombiner.Profiles/" + owner), method));
        Assert.Equal(0, CountFirmwareVersionDefinitions(compilers, method));
    }

    /// <summary>Projection and result declarations cannot inflate compiler aggregates again.</summary>
    [Theory]
    [InlineData("IcFiles", "IcRuleCompiler", "IcContractProjector")]
    [InlineData("V2", "V2CompositionPlanCompiler", "V2CompositionPlanCompileResult")]
    public void MovedTypeDeclarationsCannotReturnToCompilerFiles(string folder, string compiler, string type)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(compiler);
        ArgumentNullException.ThrowIfNull(type);
        string directory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Profiles");
        string compilerDirectory = Path.Combine(directory, folder);
        string source = string.Join('\n', Directory.GetFiles(compilerDirectory, compiler + ".*.cs")
            .Append(Path.Combine(compilerDirectory, compiler + ".cs")).Select(File.ReadAllText));

        Assert.DoesNotMatch(@"\bclass\s+" + Regex.Escape(type) + @"\b", source);
    }
}

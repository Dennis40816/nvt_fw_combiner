using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Protects declared reference Header resolution and cascade placement admission.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>A valid A-only request admits both Headers and publishes only its selected bank.</summary>
    [Fact]
    public void AOnlyWithBothDeclaredHeadersCompiles()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        selection = selection with { Facts = selection.Facts.SetItem("setting.banks", IcFactValue.String("a")) };
        request = request with { Banks = [request.Banks[0]] };

        IcCompiledRulePlan result = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(2, result.CapturedReferences.Length);
        Assert.Equal("a-bank", Assert.Single(result.BankValidations.Keys));
        Assert.DoesNotContain(result.Plan.OrderedOperations,
            static operation => operation.OperationId.StartsWith("b-bank/", StringComparison.Ordinal));
        Assert.Equal("a-bank/publish", result.Plan.OrderedOperations[^1].OperationId);
    }

    /// <summary>Both bank Headers must be declared even when only A is selected.</summary>
    [Theory]
    [InlineData("a-bank")]
    [InlineData("b-bank")]
    public void AOnlyRequiresBothDeclaredReferenceHeaders(string bankId)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcLocatedField header = DeclaredHeader(selection, bankId);
        selection = selection with
        {
            Facts = selection.Facts.SetItem("setting.banks", IcFactValue.String("a")),
            Layout = selection.Layout with { Fields = selection.Layout.Fields.Remove(header) },
        };
        request = request with { Banks = [request.Banks[0]] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("unique declared reference TP Flash Header: " + bankId, error.Subject);
    }

    /// <summary>Two Headers in one declared bank cannot be resolved by choosing the first.</summary>
    [Fact]
    public void DuplicateReferenceHeaderFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcLocatedField header = DeclaredHeader(selection, "a-bank");
        selection = selection with { Layout = selection.Layout with { Fields = selection.Layout.Fields.Add(header) } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("unique declared reference TP Flash Header: a-bank", error.Subject);
    }

    /// <summary>A Merge input locator cannot substitute for a captured reference Header.</summary>
    [Fact]
    public void MergeHeaderSpaceCannotAdmitReplaceReference()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcLocatedField header = DeclaredHeader(selection, "a-bank");
        IcLocator.Range locator = Assert.IsType<IcLocator.Range>(header.Resolved.At);
        IcAddressedRange range = IcRuleRanges.Resolve(selection.Layout, locator.Endpoint);
        IcLocatedField changed = header with
        {
            Resolved = header.Resolved with
            {
                At = new IcLocator.Range(new IcEndpoint.Absolute("tp-a-input", range.Range, selection.Layout.Mark)),
            },
        };
        selection = selection with { Layout = selection.Layout with { Fields = selection.Layout.Fields.Replace(header, changed) } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("unique declared reference TP Flash Header: a-bank", error.Subject);
    }

    /// <summary>Header locators must retain the same bank-relative range.</summary>
    [Theory]
    [InlineData("a-bank")]
    [InlineData("b-bank")]
    public void HeaderLocatorShiftedByOneByteFailsClosed(string bankId)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcLocatedField header = DeclaredHeader(selection, bankId);
        IcLocator.Range locator = Assert.IsType<IcLocator.Range>(header.Resolved.At);
        ByteRange range = IcRuleRanges.Resolve(selection.Layout, locator.Endpoint).Range;
        IcLocatedField changed = header with
        {
            Resolved = header.Resolved with
            {
                At = new IcLocator.Range(new IcEndpoint.Absolute(CompositionAddressSpaceIds.ReferenceBase,
                    new ByteRange(range.Start + 1, range.Length), selection.Layout.Mark)),
            },
        };
        selection = selection with { Layout = selection.Layout with { Fields = selection.Layout.Fields.Replace(header, changed) } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("bank Header relative locator", error.Subject);
    }

    /// <summary>The B Header cannot declare a different scalar layout from the A Header.</summary>
    [Theory]
    [InlineData("ilm-start-address-in-bin")]
    [InlineData("ilm-size")]
    public void BankHeaderScalarLayoutsMustAgree(string fieldId)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcLocatedField header = DeclaredHeader(selection, "b-bank");
        IcMetadataField field = Assert.Single(header.Resolved.Fields, item => item.Id == fieldId);
        IcLocator.Range locator = Assert.IsType<IcLocator.Range>(field.At);
        IcAddressedRange range = IcRuleRanges.Resolve(selection.Layout, locator.Endpoint);
        IcMetadataField changed = field with
        {
            At = new IcLocator.Range(new IcEndpoint.Absolute(range.Space,
                new ByteRange(range.Range.Start + 1, range.Range.Length), selection.Layout.Mark)),
        };
        IcLocatedField changedHeader = header with
        {
            Resolved = header.Resolved with { Fields = header.Resolved.Fields.Replace(field, changed) },
        };
        selection = selection with { Layout = selection.Layout with { Fields = selection.Layout.Fields.Replace(header, changedHeader) } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Contains("bank Header field layouts differ", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A two-chip bank without a placement policy compiles as V2 does. Only that bank loses placement checks.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-ab-merge-1024k")]
    [InlineData("NT51951", "nt51951-ab-merge-1024k")]
    public void PartialCascadeWithoutBankPlacementPolicyKeepsTheOtherBankChecks(string ic, string map)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, $"ab-replace@{map}@2-ic", 2);
        IcBankReplaceCompileRequest request = PartialRequest(catalog, selection, 2);
        IcBankReplaceRequest bank = request.Banks[0];
        request = request with { Banks = [bank with { Processor = bank.Processor with { Placement = null } }, request.Banks[1]] };

        IcCompiledRulePlan actual = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.DoesNotContain(actual.BankValidations.GetValueOrDefault(bank.BankInstanceId, []),
            static validation => validation is CompiledFirmwareConfigBackupPlacementAuthorityValidation or
                CompiledFirmwareConfigBackupExpectedAddressValidation);
        ImmutableArray<CompiledValidationRequirement> kept = actual.BankValidations[request.Banks[1].BankInstanceId];
        _ = Assert.Single(kept, static validation => validation is CompiledFirmwareConfigBackupPlacementAuthorityValidation);
        _ = Assert.Single(kept, static validation => validation is CompiledFirmwareConfigBackupExpectedAddressValidation);
    }

    private static IcLocatedField DeclaredHeader(IcRuleSelection selection, string bankId)
    {
        ByteRange bank = selection.Layout.Regions[bankId].Range;
        return Assert.Single(selection.Layout.Fields, field => field.DefinitionId == "type-ab-tp-flash-header" &&
            field.Resolved.At is IcLocator.Range { Endpoint.Space: CompositionAddressSpaceIds.ReferenceBase } locator &&
            bank.Contains(IcRuleRanges.Resolve(selection.Layout, locator.Endpoint).Range));
    }

    private static V2RuntimeReferenceReplacePostbuildPolicy? PartialPlacement(IcRuleCatalog catalog, IcRuleSelection local)
    {
        IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(catalog.Invocations[local.Plan.Steps[0].Run!]);
        return invocation.Placement is { } placement ? ResolvePartialPlacement(local, placement) : null;
    }

    private static V2RuntimeReferenceReplacePostbuildPolicy ResolvePartialPlacement(IcRuleSelection local, IcPlacement placement)
    {
        long count = IcRuleSelector.ParseInteger(local.Facts["ic-count"]);
        IcExpectedPlacement expected = Assert.Single(placement.ExpectedStart, item => item.IcCount == count);
        ByteRange authority = IcRuleRanges.Resolve(local.Layout, placement.Within).Range;
        ByteRange backup = IcRuleRanges.Resolve(local.Layout, expected.At).Range;
        return new V2RuntimeReferenceReplacePostbuildPolicy("synthetic-placement", null, null, null,
            authority, authority, backup.Start, placement.Length,
            "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");
    }
}

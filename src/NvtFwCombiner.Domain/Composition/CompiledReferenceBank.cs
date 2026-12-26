using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Trusted AB finalization already declared by the selected layout's processor contract.</summary>
public enum BankReferenceFinalizationKind
{
    /// <summary>Restore the three checked B Header addresses after the local postbuild.</summary>
    RestoreAddresses,
    /// <summary>Run the trusted AB stage after local postbuild to relocate B Header addresses and CRC.</summary>
    RunAbHeaderProcessor,
}

/// <summary>Versioned identity of the compiler-owned checked bank composition.</summary>
public static class BankReferenceReplaceDefinition
{
    /// <summary>Versioned semantics of the compiler-owned checked bank composition.</summary>
    public const string CompilerSemanticId = "nfc.compiler.profile-bundle-v2.runtime-bank-reference-replace.v1";
}

/// <summary>One selected bank's immutable local compilation, reference identity and final output placement.</summary>
public sealed class CompiledReferenceBank
{
    internal CompiledReferenceBank(string bankId, string workspaceId, ByteRange outputRange,
        FirmwareArtifactIdentity reference, CompiledComposition local)
    {
        BankId = RequiredValue.NotBlank(bankId);
        WorkspaceId = RequiredValue.NotBlank(workspaceId);
        OutputRange = outputRange;
        Reference = reference;
        LocalComposition = local;
    }

    /// <summary>Canonical region-instance identity.</summary>
    public string BankId { get; }
    /// <summary>Private engine-owned local workspace.</summary>
    public string WorkspaceId { get; }
    /// <summary>Bank placement in the complete AB output address space.</summary>
    public ByteRange OutputRange { get; }
    /// <summary>Exact derived local reference, identified in the reserved private-input namespace.</summary>
    public FirmwareArtifactIdentity Reference { get; }
    /// <summary>Original trusted local compiler result, including every validation obligation.</summary>
    public CompiledComposition LocalComposition { get; }
}

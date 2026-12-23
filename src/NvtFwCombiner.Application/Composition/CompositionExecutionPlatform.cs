using NvtFwCombiner.Application.Ports;

#pragma warning disable CS1591 // Infrastructure adapter contracts are not end-user API.

namespace NvtFwCombiner.Application.Composition;

/// <summary>One host path that execution must never overwrite.</summary>
public sealed record CompositionExecutionProtectedPath(
    string Path,
    string Description);

/// <summary>Caller-selected target for one compiled additional delivery.</summary>
public sealed record CompositionExecutionDeliveryTarget(
    string DeliveryKind,
    OutputTarget Target,
    IReadOnlyList<CompositionExecutionProtectedPath> ProtectedPaths);

/// <summary>Host destination request derived by the Application execution owner.</summary>
public sealed record CompositionExecutionDestinationRequest(
    bool Build,
    string OutputDirectory,
    string OutputFileName,
    bool OutputPathUsesAutomaticName,
    IReadOnlyList<InputArtifactBinding> Bindings,
    IReadOnlyList<CompositionExecutionProtectedPath> AdditionalProtectedPaths,
    CompositionExecutionDeliveryTarget? AdditionalDelivery,
    CompositionOutputBundleIntent? BundleDelivery = null,
    CompositionOutputBundleCommitArtifact? Intermediate = null);

/// <summary>Platform writers admitted for one Preview or Build operation.</summary>
public sealed record CompositionExecutionDestination(
    ICompositionOutputWriter? OutputWriter,
    ICompositionDeliveryWriter? DeliveryWriter)
{
    /// <summary>Why the destination was refused, or null; a refused destination has no writers.</summary>
    public CompositionRefusal? Refusal { get; init; }
}

/// <summary>Creates platform output adapters without owning workflow or byte semantics.</summary>
public interface ICompositionExecutionDestinationProvider
{
    CompositionExecutionDestination Prepare(
        CompositionExecutionDestinationRequest request);
}

/// <summary>One exact external-processor generation captured for execution.</summary>
public sealed record CompositionExternalProcessorLease(
    long Generation,
    IExternalProcessor? Processor);

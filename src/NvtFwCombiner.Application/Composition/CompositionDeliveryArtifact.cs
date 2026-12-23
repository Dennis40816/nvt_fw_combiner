namespace NvtFwCombiner.Application.Composition;

/// <summary>One file a run delivered beside its primary output, as the writer receipt reported it.</summary>
/// <param name="Role">Writer receipt role: additional-delivery, intermediate or source.</param>
/// <param name="BindingId">Delivery kind, or the declaration or source binding the file came from.</param>
/// <param name="OutputPath">Full path of the delivered file.</param>
/// <param name="OutputFileName">Delivered file name.</param>
/// <param name="Sha256">Lowercase SHA-256 of the delivered bytes.</param>
public sealed record CompositionDeliveryArtifact(
    string Role,
    string? BindingId,
    string OutputPath,
    string OutputFileName,
    string Sha256);

using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// A factory that creates <see cref="IColorTransform"/> instances its own way, for example from its own definition
/// files. Providers are registered explicitly with <see cref="ColorManagement.Register"/>; there is no discovery by
/// reflection or assembly scanning. The built-in AgX provider is always present.
/// </summary>
public interface IColorManagementProvider
{
    /// <summary>
    /// Gets the stable identifier callers use to select this provider in <see cref="ColorTransformRequest.ProviderId"/>.
    /// Compared case-insensitively.
    /// </summary>
    string Id { get; }

    /// <summary>Gets a human-readable name of the provider.</summary>
    string Name { get; }

    /// <summary>
    /// Gets a value indicating whether the provider can create transforms right now (for example, whether its native
    /// components could be loaded on this platform).
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>Gets a short description of the provider's state (version, or why it is unavailable); may be <see langword="null"/>.</summary>
    string Detail { get; }

    /// <summary>Creates a transform for a request.</summary>
    /// <param name="request">The request; <see cref="ColorTransformRequest.ProviderId"/> names this provider.</param>
    /// <returns>The transform. Implementations throw rather than return <see langword="null"/> when they cannot honour the request.</returns>
    IColorTransform CreateTransform(ColorTransformRequest request);
}

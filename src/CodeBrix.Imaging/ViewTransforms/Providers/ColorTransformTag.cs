namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// Records which transform and provider actually produced an image, and whether a fallback replaced the requested
/// provider. Every image a view transform produces carries one in <see cref="Metadata.ImageMetadata.ColorTransformTag"/>.
/// </summary>
public sealed class ColorTransformTag
{
    /// <summary>Initializes a new tag.</summary>
    /// <param name="providerId">The identifier of the provider whose transform produced the image.</param>
    /// <param name="transformName">The description of the transform that produced the image.</param>
    /// <param name="outputEncoding">The display encoding of the produced image.</param>
    /// <param name="requestedProviderId">The provider that was asked for; <see langword="null"/> when the transform was passed in directly.</param>
    /// <param name="isFallback">Whether the built-in transform replaced the requested provider.</param>
    /// <param name="fallbackReason">Why the fallback happened; <see langword="null"/> when <paramref name="isFallback"/> is false.</param>
    /// <param name="policy">The policy the request was resolved under; <see langword="null"/> when the transform was passed in directly.</param>
    public ColorTransformTag(
        string providerId,
        string transformName,
        DisplayEncoding outputEncoding,
        string requestedProviderId = null,
        bool isFallback = false,
        string fallbackReason = null,
        ExternalProviderPolicy? policy = null)
    {
        this.ProviderId = providerId;
        this.TransformName = transformName;
        this.OutputEncoding = outputEncoding;
        this.RequestedProviderId = requestedProviderId;
        this.IsFallback = isFallback;
        this.FallbackReason = fallbackReason;
        this.Policy = policy;
    }

    /// <summary>Gets the identifier of the provider whose transform produced the image.</summary>
    public string ProviderId { get; }

    /// <summary>Gets the description of the transform that produced the image.</summary>
    public string TransformName { get; }

    /// <summary>
    /// Gets the display encoding of the produced image. The image's <see cref="Metadata.ImageMetadata.IccProfile"/>
    /// describes it for <see cref="DisplayEncoding.DisplayP3"/>, is <see langword="null"/> for
    /// <see cref="DisplayEncoding.Srgb"/> (a missing profile means sRGB) and is <see langword="null"/> for
    /// <see cref="DisplayEncoding.Other"/>, whose meaning only the transform's author knows.
    /// </summary>
    public DisplayEncoding OutputEncoding { get; }

    /// <summary>Gets the provider that was asked for, or <see langword="null"/> when the transform was passed in directly.</summary>
    public string RequestedProviderId { get; }

    /// <summary>Gets a value indicating whether the built-in transform replaced the requested provider.</summary>
    public bool IsFallback { get; }

    /// <summary>Gets why the fallback happened, or <see langword="null"/> when there was none.</summary>
    public string FallbackReason { get; }

    /// <summary>Gets the policy the request was resolved under, or <see langword="null"/> when the transform was passed in directly.</summary>
    public ExternalProviderPolicy? Policy { get; }

    /// <summary>Creates a tag describing a transform used directly, without a request.</summary>
    /// <param name="transform">The transform.</param>
    /// <returns>The tag.</returns>
    public static ColorTransformTag For(IColorTransform transform)
        => new(transform.ProviderId, transform.Name, transform.OutputEncoding);

    /// <inheritdoc/>
    public override string ToString()
        => this.IsFallback
            ? $"{this.ProviderId}: {this.TransformName} [FALLBACK from '{this.RequestedProviderId}': {this.FallbackReason}]"
            : $"{this.ProviderId}: {this.TransformName}";
}

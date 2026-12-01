using System;

namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// The result of <see cref="ColorManagement.Resolve"/>: the transform that will actually be used, together with the
/// <see cref="ColorTransformTag"/> that records how it was chosen. It is itself an <see cref="IColorTransform"/>, so it
/// can be passed straight to <see cref="ViewTransform.Apply(Film.SceneLinearFilm, IColorTransform, ViewTransformOptions)"/>,
/// which then stamps this tag (including any fallback) on the produced image.
/// </summary>
public sealed class ResolvedColorTransform : IColorTransform
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="transform">The transform that will be used.</param>
    /// <param name="tag">The tag describing how it was chosen.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ResolvedColorTransform(IColorTransform transform, ColorTransformTag tag)
    {
        this.Transform = transform ?? throw new ArgumentNullException(nameof(transform));
        this.Tag = tag ?? throw new ArgumentNullException(nameof(tag));
    }

    /// <summary>Gets the transform that will be used.</summary>
    public IColorTransform Transform { get; }

    /// <summary>Gets the tag describing which provider produced the transform and whether a fallback happened.</summary>
    public ColorTransformTag Tag { get; }

    /// <summary>Gets a value indicating whether the built-in transform replaced the requested provider.</summary>
    public bool IsFallback => this.Tag.IsFallback;

    /// <inheritdoc/>
    public string ProviderId => this.Transform.ProviderId;

    /// <inheritdoc/>
    public string Name => this.Transform.Name;

    /// <inheritdoc/>
    public DisplayEncoding OutputEncoding => this.Transform.OutputEncoding;

    /// <inheritdoc/>
    public void Apply(Span<float> pixels, int width, int height, int stride) => this.Transform.Apply(pixels, width, height, stride);

    /// <inheritdoc/>
    public override string ToString() => this.Tag.ToString();
}

using System;

namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// A view transform: turns scene-linear colour into display-encoded colour. This is the shared core every
/// colour-management source produces (the built-in AgX transform, a LUT chain, or an external provider), and the
/// only thing the rest of the pipeline (exposure, dither, quantizing) sees.
/// </summary>
/// <remarks>
/// <para>
/// Input contract for <see cref="Apply"/>: interleaved R, G, B, A single-precision values; colour is scene-linear with
/// Rec.709 primaries and D65 white, with STRAIGHT (unpremultiplied) alpha, already sanitized (finite, not negative)
/// and with any exposure already applied; alpha is in [0, 1].
/// </para>
/// <para>
/// Output contract: the colour channels are replaced in place by display-encoded values (nominally 0 to 1) in the
/// encoding reported by <see cref="OutputEncoding"/>. Alpha must be left unchanged.
/// </para>
/// <para>
/// Implementations must be safe to call concurrently from several threads on different pixel blocks; the pipeline
/// processes rows in parallel.
/// </para>
/// </remarks>
public interface IColorTransform
{
    /// <summary>Gets the identifier of the provider that created this transform (see <see cref="IColorManagementProvider.Id"/>).</summary>
    string ProviderId { get; }

    /// <summary>Gets a human-readable description of the transform, recorded in the tag of every image it produces.</summary>
    string Name { get; }

    /// <summary>Gets the display encoding of the values <see cref="Apply"/> writes.</summary>
    DisplayEncoding OutputEncoding { get; }

    /// <summary>Applies the transform in place to a block of pixels.</summary>
    /// <param name="pixels">The pixel block: <paramref name="height"/> rows of <paramref name="width"/> RGBA pixels (four floats each).</param>
    /// <param name="width">The number of pixels in each row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="stride">The distance, in floats, between the starts of consecutive rows; at least <c>width * 4</c>.</param>
    void Apply(Span<float> pixels, int width, int height, int stride);
}

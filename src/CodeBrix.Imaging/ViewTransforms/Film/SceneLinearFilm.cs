using System;

namespace CodeBrix.Imaging.ViewTransforms.Film;

/// <summary>
/// Wraps a renderer's scene-linear float film exactly as it is: no copy is made and the film is never written to.
/// </summary>
/// <remarks>
/// The default <see cref="SceneLinearFilmLayout"/> matches the film layout of CodeBrix.Graphics3D.Cycles: float32,
/// tightly packed, 4 floats per pixel (R, G, B, A), rows stored bottom to top, premultiplied alpha, scene-linear
/// Rec.709 primaries, unclamped. Pass a different layout for other sources.
/// </remarks>
public sealed class SceneLinearFilm
{
    /// <summary>Wraps film memory.</summary>
    /// <param name="pixels">The film floats. The memory is read, never written, and must not change while a view transform runs on it.</param>
    /// <param name="width">The film width in pixels.</param>
    /// <param name="height">The film height in pixels.</param>
    /// <param name="layout">The layout; <see langword="null"/> means <see cref="SceneLinearFilmLayout.Default"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive or <paramref name="pixels"/> is too short for the layout.</exception>
    public SceneLinearFilm(ReadOnlyMemory<float> pixels, int width, int height, SceneLinearFilmLayout layout = null)
    {
        layout ??= SceneLinearFilmLayout.Default;
        layout.Validate(pixels.Length, width, height);
        this.Pixels = pixels;
        this.Width = width;
        this.Height = height;
        this.Layout = layout;
    }

    /// <summary>Gets the wrapped film floats.</summary>
    public ReadOnlyMemory<float> Pixels { get; }

    /// <summary>Gets the film width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the film height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the layout of <see cref="Pixels"/>.</summary>
    public SceneLinearFilmLayout Layout { get; }
}

using System;
using System.Buffers;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Film;
using CodeBrix.Imaging.ViewTransforms.Internal;
using CodeBrix.Imaging.ViewTransforms.Looks;
using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Turns scene-linear float film (for example a path tracer's render) into a display-ready image through a view
/// transform. The pipeline is: read the film (rows flipped to top-down order as they are read; exposure; unpremultiply;
/// NaN, infinity and negative values sanitized), apply the view transform, then dither and quantize to 8 or 16 bits.
/// </summary>
/// <remarks>
/// <para>
/// Every method returns an <c>Image&lt;Rgba32&gt;</c> (for <see cref="OutputBitDepth.Bits8"/>) or an
/// <c>Image&lt;Rgba64&gt;</c> (for <see cref="OutputBitDepth.Bits16"/>) as <see cref="Image"/>, with straight alpha unless
/// <see cref="ViewTransformOptions.Alpha"/> asks for premultiplied. The image's
/// <see cref="Metadata.ImageMetadata.ColorTransformTag"/> records which transform and provider produced it and whether a
/// fallback happened.
/// </para>
/// <para>
/// The image's <see cref="Metadata.ImageMetadata.IccProfile"/> describes the display encoding the transform produced:
/// an ICC profile for <see cref="DisplayEncoding.DisplayP3"/>, none for <see cref="DisplayEncoding.Srgb"/> (a missing
/// profile means sRGB) and none for <see cref="DisplayEncoding.Other"/>, which the caller must describe. A profile set
/// in <see cref="ViewTransformOptions.IccProfile"/> replaces the automatic one. The profile is metadata only; it never
/// changes the pixels.
/// </para>
/// <para>The source film is never modified. CodeBrix.Imaging includes no third-party LUTs.</para>
/// </remarks>
public static class ViewTransform
{
    /// <summary>Applies the built-in AgX view transform to film.</summary>
    /// <param name="film">The film.</param>
    /// <param name="options">The options; <see langword="null"/> means defaults (sRGB, no look, 8-bit, dithered).</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="film"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static Image AgX(SceneLinearFilm film, AgxOptions options = null)
        => Apply(film, new AgxColorTransform(options), options);

    /// <summary>Applies the built-in AgX view transform to film held in a span.</summary>
    /// <param name="pixels">The film floats; read only.</param>
    /// <param name="width">The film width in pixels.</param>
    /// <param name="height">The film height in pixels.</param>
    /// <param name="layout">The film layout; <see langword="null"/> means <see cref="SceneLinearFilmLayout.Default"/>.</param>
    /// <param name="options">The options; <see langword="null"/> means defaults.</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The size is invalid or <paramref name="pixels"/> is too short.</exception>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static Image AgX(ReadOnlySpan<float> pixels, int width, int height, SceneLinearFilmLayout layout = null, AgxOptions options = null)
        => Apply(pixels, width, height, layout, new AgxColorTransform(options), options);

    /// <summary>
    /// Applies the built-in AgX view transform to the root frame of an <c>Image&lt;RgbaVector&gt;</c> holding scene-linear
    /// Rec.709 values (top row first).
    /// </summary>
    /// <param name="source">The source image; read only.</param>
    /// <param name="options">The options; <see langword="null"/> means defaults.</param>
    /// <param name="sourceAlpha">How the source alpha relates to its colour. The default is <see cref="FilmAlpha.Straight"/>, the convention of every image in this library.</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static Image AgX(Image<RgbaVector> source, AgxOptions options = null, FilmAlpha sourceAlpha = FilmAlpha.Straight)
        => Apply(source, new AgxColorTransform(options), options, sourceAlpha);

    /// <summary>
    /// Applies any view transform to film: the built-in AgX transform, a <see cref="Chains.LutChain"/>, a transform with
    /// looks (<see cref="LookColorTransform"/>) or a transform from an external provider. Pass the
    /// <see cref="ResolvedColorTransform"/> from <see cref="ColorManagement.Resolve"/> (optionally wrapped in a
    /// <see cref="LookColorTransform"/>) to have its tag, including any fallback, recorded on the image.
    /// </summary>
    /// <param name="film">The film.</param>
    /// <param name="transform">The view transform.</param>
    /// <param name="options">The exposure and output options; <see langword="null"/> means defaults.</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="film"/> or <paramref name="transform"/> is <see langword="null"/>.</exception>
    public static unsafe Image Apply(SceneLinearFilm film, IColorTransform transform, ViewTransformOptions options = null)
    {
        if (film is null)
        {
            throw new ArgumentNullException(nameof(film));
        }

        if (transform is null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        SceneLinearFilmLayout layout = film.Layout;
        using MemoryHandle handle = film.Pixels.Pin();
        PointerFilmRows rows = new(
            (float*)handle.Pointer,
            film.Width,
            film.Height,
            layout.Components,
            layout.GetStride(film.Width),
            layout.RowOrder == FilmRowOrder.BottomToTop,
            layout.Alpha == FilmAlpha.Premultiplied);
        return ViewTransformPipeline.Run(rows, transform, options, TagFor(transform));
    }

    /// <summary>Applies any view transform to film held in a span.</summary>
    /// <param name="pixels">The film floats; read only.</param>
    /// <param name="width">The film width in pixels.</param>
    /// <param name="height">The film height in pixels.</param>
    /// <param name="layout">The film layout; <see langword="null"/> means <see cref="SceneLinearFilmLayout.Default"/>.</param>
    /// <param name="transform">The view transform.</param>
    /// <param name="options">The exposure and output options; <see langword="null"/> means defaults.</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transform"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The size is invalid or <paramref name="pixels"/> is too short.</exception>
    public static unsafe Image Apply(ReadOnlySpan<float> pixels, int width, int height, SceneLinearFilmLayout layout, IColorTransform transform, ViewTransformOptions options = null)
    {
        if (transform is null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        layout ??= SceneLinearFilmLayout.Default;
        layout.Validate(pixels.Length, width, height);
        fixed (float* p = pixels)
        {
            PointerFilmRows rows = new(
                p,
                width,
                height,
                layout.Components,
                layout.GetStride(width),
                layout.RowOrder == FilmRowOrder.BottomToTop,
                layout.Alpha == FilmAlpha.Premultiplied);
            return ViewTransformPipeline.Run(rows, transform, options, TagFor(transform));
        }
    }

    /// <summary>
    /// Applies any view transform to the root frame of an <c>Image&lt;RgbaVector&gt;</c> holding scene-linear Rec.709
    /// values (top row first).
    /// </summary>
    /// <param name="source">The source image; read only.</param>
    /// <param name="transform">The view transform.</param>
    /// <param name="options">The exposure and output options; <see langword="null"/> means defaults.</param>
    /// <param name="sourceAlpha">How the source alpha relates to its colour. The default is <see cref="FilmAlpha.Straight"/>.</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="transform"/> is <see langword="null"/>.</exception>
    public static Image Apply(Image<RgbaVector> source, IColorTransform transform, ViewTransformOptions options = null, FilmAlpha sourceAlpha = FilmAlpha.Straight)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (transform is null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        ImageFilmRows rows = new(source, sourceAlpha == FilmAlpha.Premultiplied);
        return ViewTransformPipeline.Run(rows, transform, options, TagFor(transform));
    }

    /// <summary>
    /// Resolves a request with <see cref="ColorManagement.Resolve"/> and applies the resulting transform to film. Under
    /// <see cref="ExternalProviderPolicy.PreferExternal"/> a fallback to the built-in AgX transform (built from
    /// <paramref name="options"/>) is recorded in the image's tag; under
    /// <see cref="ExternalProviderPolicy.RequireExternal"/> a <see cref="ColorManagementException"/> is thrown instead.
    /// </summary>
    /// <param name="film">The film.</param>
    /// <param name="request">The transform request.</param>
    /// <param name="policy">The fallback policy.</param>
    /// <param name="options">The exposure and output options, and the settings of a fallback AgX transform; <see langword="null"/> means defaults.</param>
    /// <returns>An <c>Image&lt;Rgba32&gt;</c> or <c>Image&lt;Rgba64&gt;</c>, per <see cref="ViewTransformOptions.BitDepth"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="film"/> or <paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="ColorManagementException">The policy is <see cref="ExternalProviderPolicy.RequireExternal"/> and the requested provider cannot supply the transform.</exception>
    public static Image Apply(SceneLinearFilm film, ColorTransformRequest request, ExternalProviderPolicy policy, AgxOptions options = null)
    {
        if (film is null)
        {
            throw new ArgumentNullException(nameof(film));
        }

        return Apply(film, ColorManagement.Resolve(request, policy, options), options);
    }

    private static ColorTransformTag TagFor(IColorTransform transform) => transform switch
    {
        ResolvedColorTransform resolved => resolved.Tag,
        LookColorTransform looked => looked.Tag,
        _ => ColorTransformTag.For(transform),
    };
}

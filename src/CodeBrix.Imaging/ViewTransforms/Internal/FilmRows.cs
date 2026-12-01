using System;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>Read-only access to the rows of a scene-linear source, addressed in top-down picture order.</summary>
internal abstract class FilmRows
{
    protected FilmRows(int width, int height, int components, bool premultiplied)
    {
        this.Width = width;
        this.Height = height;
        this.Components = components;
        this.Premultiplied = premultiplied;
    }

    public int Width { get; }

    public int Height { get; }

    public int Components { get; }

    public bool Premultiplied { get; }

    /// <summary>Gets picture row <paramref name="y"/> (0 = top): Width * Components floats.</summary>
    public abstract ReadOnlySpan<float> GetTopDownRow(int y);
}

/// <summary>Rows of pinned film memory; the caller keeps the memory pinned while this is used.</summary>
internal sealed unsafe class PointerFilmRows : FilmRows
{
    private readonly float* basePointer;
    private readonly int stride;
    private readonly bool bottomUp;

    public PointerFilmRows(float* basePointer, int width, int height, int components, int stride, bool bottomUp, bool premultiplied)
        : base(width, height, components, premultiplied)
    {
        this.basePointer = basePointer;
        this.stride = stride;
        this.bottomUp = bottomUp;
    }

    public override ReadOnlySpan<float> GetTopDownRow(int y)
    {
        int source = this.bottomUp ? this.Height - 1 - y : y;
        return new ReadOnlySpan<float>(this.basePointer + ((long)source * this.stride), this.Width * this.Components);
    }
}

/// <summary>Rows of the root frame of an <c>Image&lt;RgbaVector&gt;</c> (top-down, four floats per pixel).</summary>
internal sealed class ImageFilmRows : FilmRows
{
    private readonly Buffer2D<RgbaVector> buffer;

    public ImageFilmRows(Image<RgbaVector> image, bool premultiplied)
        : base(image.Width, image.Height, 4, premultiplied)
        => this.buffer = image.GetRootFramePixelBuffer();

    public override ReadOnlySpan<float> GetTopDownRow(int y) => MemoryMarshal.Cast<RgbaVector, float>(this.buffer.DangerousGetRowSpan(y));
}

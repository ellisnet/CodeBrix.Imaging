using System;
using CodeBrix.Imaging.ViewTransforms.Internal;
using CodeBrix.Imaging.ViewTransforms.Luts;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// Bakes any <see cref="IColorTransform"/> - a <see cref="LutChain"/>, the built-in AgX transform, a transform with
/// looks, or an external provider's transform - into a single 1-D shaper plus 3-D lookup table, for example to write
/// a ".cube" file for a GPU shader or a browser.
/// </summary>
/// <remarks>
/// <para>
/// The shaper is a log2 encoding (<see cref="LutBakeOptions.Shaper"/>) tabulated over 0 to its
/// <see cref="Log2ShaperStage.LinearMaximum"/>, so high-dynamic-range input survives up to that value. Each node of
/// the 3-D table holds what the transform makes of the scene-linear colour the node's shaped coordinates decode to;
/// the transform is run on all nodes in one call through <see cref="IColorTransform.Apply"/>.
/// </para>
/// <para>
/// Baking is optional and approximates the transform: applying the stages directly is more precise. The error is
/// largest in the deep shadows (below one shaper step, where the 1-D shaper interpolates linearly from 0) and
/// where the transform bends sharply between table nodes.
/// </para>
/// </remarks>
public static class ColorTransformBaker
{
    /// <summary>Bakes a transform into a shaper and a 3-D table.</summary>
    /// <param name="transform">The transform; its output is stored as it is (non-finite values become 0).</param>
    /// <param name="options">The bake settings; <see langword="null"/> means defaults.</param>
    /// <returns>
    /// A combined <see cref="CubeLut"/>: <see cref="CubeLut.Lut1D"/> is the shaper (domain 0 to the shaper's linear
    /// maximum), <see cref="CubeLut.Lut3D"/> the table (domain 0 to 1). Apply it with
    /// <see cref="LutChain.FromCube"/>, or write it with <see cref="CubeLutFile.Write(CubeLut, string)"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="transform"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A size in <paramref name="options"/> is out of range.</exception>
    public static CubeLut Bake(IColorTransform transform, LutBakeOptions options = null)
    {
        if (transform is null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        options ??= new LutBakeOptions();
        int size = options.LutSize;
        int shaperSize = options.ShaperSize;
        if (size < Lut3D.MinimumSize || size > Lut3D.MaximumSize)
        {
            throw new ArgumentOutOfRangeException(nameof(options), size, $"LutSize must be between {Lut3D.MinimumSize} and {Lut3D.MaximumSize}.");
        }

        if (shaperSize < Lut1D.MinimumSize || shaperSize > Lut1D.MaximumSize)
        {
            throw new ArgumentOutOfRangeException(nameof(options), shaperSize, $"ShaperSize must be between {Lut1D.MinimumSize} and {Lut1D.MaximumSize}.");
        }

        Log2ShaperStage shaper = options.Shaper
            ?? (transform is LutChain chain && chain.Stages.Count > 0 && chain.Stages[0] is Log2ShaperStage first && !first.IsInverse ? first : new Log2ShaperStage());

        // The 1-D shaper: linear input points from 0 to the top of the log range.
        float top = shaper.LinearMaximum;
        float[] curve = new float[shaperSize];
        for (int i = 0; i < shaperSize; i++)
        {
            curve[i] = shaper.Encode((float)(top * (i / (double)(shaperSize - 1))));
        }

        float[] domainMax = { top, top, top };
        Lut1D shaperLut = new(curve, curve, curve, null, domainMax);

        // The 3-D table: decode each node's shaped coordinates and run the transform on all nodes at once.
        float[] axis = new float[size];
        for (int i = 0; i < size; i++)
        {
            axis[i] = Math.Min(shaper.Decode(i / (float)(size - 1)), ViewTransformPipeline.SanitizeLimit);
        }

        int nodes = size * size * size;
        float[] pixels = new float[nodes * 4];
        int p = 0;
        for (int b = 0; b < size; b++)
        {
            for (int g = 0; g < size; g++)
            {
                for (int r = 0; r < size; r++)
                {
                    pixels[p++] = axis[r];
                    pixels[p++] = axis[g];
                    pixels[p++] = axis[b];
                    pixels[p++] = 1f;
                }
            }
        }

        transform.Apply(pixels, size, size * size, size * 4);

        float[] values = new float[nodes * 3];
        for (int n = 0; n < nodes; n++)
        {
            values[n * 3] = Finite(pixels[n * 4]);
            values[(n * 3) + 1] = Finite(pixels[(n * 4) + 1]);
            values[(n * 3) + 2] = Finite(pixels[(n * 4) + 2]);
        }

        Lut3D table = new(size, values);
        string title = string.IsNullOrWhiteSpace(options.Title) ? "Baked " + transform.Name : options.Title;
        return new CubeLut(shaperLut, table, title, title);
    }

    private static float Finite(float v) => float.IsFinite(v) ? v : 0f;
}

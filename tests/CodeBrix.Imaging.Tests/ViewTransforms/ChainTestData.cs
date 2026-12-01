using System;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Luts;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

/// <summary>
/// Lookup tables, chains and films generated in code for the LUT-chain tests. No LUT file is read: every table here
/// is computed from a formula, so the tests carry no third-party data.
/// </summary>
internal static class ChainTestData
{
    /// <summary>
    /// A display "tone" table for log-shaped input: a per-channel sigmoid on the shaped value with a little
    /// cross-talk toward the mean, producing display-encoded values in 0..1.
    /// </summary>
    public static Lut3D ToneTable(int size)
    {
        float[] values = new float[size * size * size * 3];
        float last = size - 1;
        int index = 0;
        for (int b = 0; b < size; b++)
        {
            for (int g = 0; g < size; g++)
            {
                for (int r = 0; r < size; r++)
                {
                    float sr = r / last, sg = g / last, sb = b / last;
                    float mean = (sr + sg + sb) / 3f;
                    values[index++] = Tone((0.9f * sr) + (0.1f * mean));
                    values[index++] = Tone((0.9f * sg) + (0.1f * mean));
                    values[index++] = Tone((0.9f * sb) + (0.1f * mean));
                }
            }
        }

        return new Lut3D(size, values);
    }

    /// <summary>The sigmoid behind <see cref="ToneTable"/>, normalised to meet 0 and 1 at the ends.</summary>
    public static float Tone(float s)
    {
        static double Raw(double x) => 1.0 / (1.0 + Math.Exp(-9.0 * (x - 0.6)));
        double lo = Raw(0), hi = Raw(1);
        return (float)((Raw(s) - lo) / (hi - lo));
    }

    /// <summary>A typical chain: Rec.709 to Rec.2020, a log2 shaper, then a 33-node tone table.</summary>
    public static LutChain TypicalChain(LutInterpolation interpolation = LutInterpolation.Tetrahedral)
        => new(
            new LutChainStage[]
            {
                MatrixStage.Conversion(LinearPrimaries.Rec709, LinearPrimaries.Rec2020),
                new Log2ShaperStage(0.18f, -10f, 6.5f),
                new Lut3DStage(ToneTable(33), interpolation),
            },
            name: "typical");

    /// <summary>Random scene-linear RGBA floats spanning about -10 to +8 stops, with alpha in 0..1.</summary>
    public static float[] RandomFilm(int width, int height, int seed)
    {
        Random random = new(seed);
        float[] film = new float[width * height * 4];
        for (int i = 0; i < film.Length; i++)
        {
            film[i] = (i % 4) == 3 ? (float)random.NextDouble() : (float)(0.18 * Math.Pow(2, (random.NextDouble() * 18) - 10));
        }

        return film;
    }
}

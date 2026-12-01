using System;
using System.Globalization;
using System.Numerics;
using CodeBrix.Imaging.ViewTransforms.Internal;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A chain stage that multiplies each colour by a 3x3 matrix: red out = M[0] * red + M[1] * green + M[2] * blue,
/// and likewise rows 1 and 2 for green and blue. Typical uses are a change of primaries before a lookup table built
/// for another colour space (<see cref="Conversion"/>) and a creative channel mix.
/// </summary>
/// <remarks>The result is not clamped; a following stage decides what to do with negative or large values.</remarks>
public sealed class MatrixStage : LutChainStage
{
    private readonly float[] matrix;
    private readonly string name;

    /// <summary>Creates the stage from a row-major matrix.</summary>
    /// <param name="rowMajorMatrix">Nine finite numbers, row by row. The array is copied.</param>
    /// <param name="name">A short description, or <see langword="null"/> for one listing the values.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rowMajorMatrix"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The array does not hold nine finite numbers.</exception>
    public MatrixStage(float[] rowMajorMatrix, string name = null)
    {
        if (rowMajorMatrix is null)
        {
            throw new ArgumentNullException(nameof(rowMajorMatrix));
        }

        if (rowMajorMatrix.Length != 9)
        {
            throw new ArgumentException($"A 3x3 matrix needs nine numbers; this array holds {rowMajorMatrix.Length}.", nameof(rowMajorMatrix));
        }

        foreach (float v in rowMajorMatrix)
        {
            if (!float.IsFinite(v))
            {
                throw new ArgumentException("Every matrix value must be finite.", nameof(rowMajorMatrix));
            }
        }

        this.matrix = (float[])rowMajorMatrix.Clone();
        this.name = string.IsNullOrWhiteSpace(name)
            ? "matrix [" + string.Join(", ", Array.ConvertAll(this.matrix, v => v.ToString("0.######", CultureInfo.InvariantCulture))) + "]"
            : name;
    }

    /// <summary>Gets the nine matrix values, row by row.</summary>
    public ReadOnlySpan<float> Matrix => this.matrix;

    /// <inheritdoc/>
    public override string Name => this.name;

    /// <summary>
    /// Creates the linear conversion matrix from one set of primaries to another (both with a D65 white), derived at
    /// run time from the published primaries.
    /// </summary>
    /// <param name="from">The primaries of the input colour.</param>
    /// <param name="to">The primaries of the output colour.</param>
    /// <returns>The stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is not a defined <see cref="LinearPrimaries"/>.</exception>
    public static MatrixStage Conversion(LinearPrimaries from, LinearPrimaries to)
    {
        Matrix3 m = ColorMath.Conversion(ToPrimaries(from, nameof(from)), ToPrimaries(to, nameof(to)));
        return new MatrixStage(m.ToRowMajorFloats(), $"matrix {from} to {to}");
    }

    /// <summary>Creates the stage that undoes this one.</summary>
    /// <returns>The inverse matrix stage.</returns>
    /// <exception cref="ArgumentException">The matrix is singular.</exception>
    public MatrixStage Invert()
    {
        float[] m = this.matrix;
        Matrix3 inverse = new Matrix3(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8]).Invert();
        return new MatrixStage(inverse.ToRowMajorFloats(), "inverse of " + this.name);
    }

    /// <inheritdoc/>
    internal override void Apply(Span<float> red, Span<float> green, Span<float> blue)
    {
        float[] m = this.matrix;
        float m0 = m[0], m1 = m[1], m2 = m[2], m3 = m[3], m4 = m[4], m5 = m[5], m6 = m[6], m7 = m[7], m8 = m[8];
        int n = red.Length;
        int i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            Vector<float> v0 = new(m0), v1 = new(m1), v2 = new(m2), v3 = new(m3), v4 = new(m4), v5 = new(m5), v6 = new(m6), v7 = new(m7), v8 = new(m8);
            for (; i <= n - w; i += w)
            {
                Vector<float> r = new(red.Slice(i)), g = new(green.Slice(i)), b = new(blue.Slice(i));
                (((v0 * r) + (v1 * g)) + (v2 * b)).CopyTo(red.Slice(i));
                (((v3 * r) + (v4 * g)) + (v5 * b)).CopyTo(green.Slice(i));
                (((v6 * r) + (v7 * g)) + (v8 * b)).CopyTo(blue.Slice(i));
            }
        }

        for (; i < n; i++)
        {
            float r = red[i], g = green[i], b = blue[i];
            red[i] = ((m0 * r) + (m1 * g)) + (m2 * b);
            green[i] = ((m3 * r) + (m4 * g)) + (m5 * b);
            blue[i] = ((m6 * r) + (m7 * g)) + (m8 * b);
        }
    }

    internal static RgbPrimaries ToPrimaries(LinearPrimaries primaries, string parameterName) => primaries switch
    {
        LinearPrimaries.Rec709 => RgbPrimaries.Rec709,
        LinearPrimaries.Rec2020 => RgbPrimaries.Rec2020,
        LinearPrimaries.DisplayP3 => RgbPrimaries.DisplayP3,
        _ => throw new ArgumentOutOfRangeException(parameterName, primaries, "Unknown primaries."),
    };
}

using System;
using CodeBrix.Imaging.ViewTransforms.Luts;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A chain stage that looks each colour up in a <see cref="Luts.Lut3D"/>, interpolating between its nodes
/// tetrahedrally (the default) or trilinearly.
/// </summary>
/// <remarks>
/// <para>
/// The table's own domain (a ".cube" file's DOMAIN_MIN / DOMAIN_MAX or LUT_3D_INPUT_RANGE) is honoured: input is
/// normalised through it and values outside it are clamped to it.
/// </para>
/// <para>
/// <b>A bare 3-D table applied to scene-linear data clips everything above the top of its domain (normally 1.0).</b>
/// For high-dynamic-range input put a shaper stage first - a <see cref="Log2ShaperStage"/> or a 1-D shaper
/// (<see cref="Lut1DStage"/>) - and use a table built for the shaped values.
/// </para>
/// </remarks>
public sealed class Lut3DStage : LutChainStage
{
    /// <summary>Creates the stage.</summary>
    /// <param name="lut">The table.</param>
    /// <param name="interpolation">How to work out colours between nodes. The default is <see cref="LutInterpolation.Tetrahedral"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="lut"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interpolation"/> is not a defined value.</exception>
    public Lut3DStage(Lut3D lut, LutInterpolation interpolation = LutInterpolation.Tetrahedral)
    {
        this.Lut = lut ?? throw new ArgumentNullException(nameof(lut));
        if (interpolation != LutInterpolation.Tetrahedral && interpolation != LutInterpolation.Trilinear)
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation), interpolation, "Unknown interpolation.");
        }

        this.Interpolation = interpolation;
    }

    /// <summary>Gets the table.</summary>
    public Lut3D Lut { get; }

    /// <summary>Gets how colours between nodes are worked out.</summary>
    public LutInterpolation Interpolation { get; }

    /// <inheritdoc/>
    public override string Name => this.Lut + (this.Interpolation == LutInterpolation.Tetrahedral ? ", tetrahedral" : ", trilinear");

    /// <inheritdoc/>
    internal override void Apply(Span<float> red, Span<float> green, Span<float> blue)
    {
        Lut3D lut = this.Lut;
        LutInterpolation interpolation = this.Interpolation;
        for (int i = 0; i < red.Length; i++)
        {
            lut.Sample(red[i], green[i], blue[i], interpolation, out red[i], out green[i], out blue[i]);
        }
    }
}

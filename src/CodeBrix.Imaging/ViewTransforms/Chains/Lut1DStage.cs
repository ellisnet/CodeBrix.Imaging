using System;
using CodeBrix.Imaging.ViewTransforms.Luts;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A chain stage that passes each channel through its own curve of a <see cref="Luts.Lut1D"/>: a levels or gamma
/// change, a per-channel balance, or a 1-D SHAPER that maps a wide input range onto the domain of a 3-D table that
/// follows it.
/// </summary>
/// <remarks>
/// The table's own domain (a ".cube" file's DOMAIN_MIN / DOMAIN_MAX or LUT_1D_INPUT_RANGE) is honoured: input is
/// normalised through it and values outside it are clamped to it. A 1-D table samples its input LINEARLY, so as a
/// shaper for scene-linear data it is coarse near black; <see cref="Log2ShaperStage"/> is the exact alternative.
/// </remarks>
public sealed class Lut1DStage : LutChainStage
{
    /// <summary>Creates the stage.</summary>
    /// <param name="lut">The curves.</param>
    /// <exception cref="ArgumentNullException"><paramref name="lut"/> is <see langword="null"/>.</exception>
    public Lut1DStage(Lut1D lut) => this.Lut = lut ?? throw new ArgumentNullException(nameof(lut));

    /// <summary>Gets the curves.</summary>
    public Lut1D Lut { get; }

    /// <inheritdoc/>
    public override string Name => this.Lut.ToString();

    /// <inheritdoc/>
    internal override void Apply(Span<float> red, Span<float> green, Span<float> blue)
    {
        Lut1D lut = this.Lut;
        for (int i = 0; i < red.Length; i++)
        {
            lut.Sample(red[i], green[i], blue[i], out red[i], out green[i], out blue[i]);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Luts;

namespace CodeBrix.Imaging.ViewTransforms.Looks;

/// <summary>
/// A creative grade - a CDL (slope / offset / power / saturation) or a lookup table - together with where in the
/// pipeline it is applied (<see cref="LookPlacement"/>). Apply looks to any view transform with
/// <see cref="LookColorTransform"/>.
/// </summary>
/// <remarks>
/// A look is a short list of <see cref="LutChainStage"/> instances, so anything a chain can do a look can do. Build
/// the lookup table for the values found at the chosen placement: scene-linear for
/// <see cref="LookPlacement.PreTransform"/> (where a bare 3-D table clips above 1.0, as everywhere), log-encoded for
/// <see cref="LookPlacement.LogDomain"/>, display-encoded for <see cref="LookPlacement.PostTransform"/>. Instances
/// are immutable.
/// </remarks>
public sealed class ColorLook
{
    private readonly LutChainStage[] stages;

    /// <summary>Creates a look from stages.</summary>
    /// <param name="name">The look's name, recorded in the transform name and image tag.</param>
    /// <param name="placement">Where the look is applied.</param>
    /// <param name="stages">The stages, in order; at least one.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stages"/> is <see langword="null"/> or holds a <see langword="null"/> stage.</exception>
    /// <exception cref="ArgumentException"><paramref name="stages"/> is empty or <paramref name="name"/> is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="placement"/> is not a defined value.</exception>
    public ColorLook(string name, LookPlacement placement, IEnumerable<LutChainStage> stages)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A look needs a name.", nameof(name));
        }

        if (placement != LookPlacement.PreTransform && placement != LookPlacement.LogDomain && placement != LookPlacement.PostTransform)
        {
            throw new ArgumentOutOfRangeException(nameof(placement), placement, "Unknown look placement.");
        }

        this.stages = (stages ?? throw new ArgumentNullException(nameof(stages))).ToArray();
        if (this.stages.Length == 0)
        {
            throw new ArgumentException("A look needs at least one stage.", nameof(stages));
        }

        if (Array.IndexOf(this.stages, null) >= 0)
        {
            throw new ArgumentNullException(nameof(stages), "A look cannot hold a null stage.");
        }

        this.Name = name.Trim();
        this.Placement = placement;
    }

    /// <summary>Gets the look's name.</summary>
    public string Name { get; }

    /// <summary>Gets where the look is applied.</summary>
    public LookPlacement Placement { get; }

    /// <summary>Gets the look's stages, in order.</summary>
    public IReadOnlyList<LutChainStage> Stages => this.stages;

    /// <summary>Creates a CDL look with the same slope, offset and power on every channel (see <see cref="CdlStage"/>).</summary>
    /// <param name="placement">Where the look is applied.</param>
    /// <param name="slope">The multiplier. The default is 1.</param>
    /// <param name="offset">The value added after the slope. The default is 0.</param>
    /// <param name="power">The exponent; must be positive. The default is 1.</param>
    /// <param name="saturation">The saturation applied last. The default is 1.</param>
    /// <param name="name">The look's name; <see langword="null"/> means "CDL".</param>
    /// <returns>The look.</returns>
    /// <exception cref="ArgumentException">A value is not finite, or <paramref name="power"/> is not positive.</exception>
    public static ColorLook Cdl(LookPlacement placement, float slope = 1f, float offset = 0f, float power = 1f, float saturation = 1f, string name = null)
        => new(name ?? "CDL", placement, new LutChainStage[] { new CdlStage(slope, offset, power, saturation) });

    /// <summary>Creates a look from a 3-D lookup table.</summary>
    /// <param name="placement">Where the look is applied.</param>
    /// <param name="lut">The table, built for the values found at <paramref name="placement"/>.</param>
    /// <param name="interpolation">How the table is interpolated. The default is <see cref="LutInterpolation.Tetrahedral"/>.</param>
    /// <param name="name">The look's name; <see langword="null"/> means "LUT".</param>
    /// <returns>The look.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="lut"/> is <see langword="null"/>.</exception>
    public static ColorLook FromLut(LookPlacement placement, Lut3D lut, LutInterpolation interpolation = LutInterpolation.Tetrahedral, string name = null)
        => new(name ?? "LUT", placement, new LutChainStage[] { new Lut3DStage(lut, interpolation) });

    /// <summary>Creates a look from what a ".cube" file held (its table, its curves, or its shaper and table).</summary>
    /// <param name="placement">Where the look is applied.</param>
    /// <param name="cube">The parsed file.</param>
    /// <param name="interpolation">How a 3-D table is interpolated. The default is <see cref="LutInterpolation.Tetrahedral"/>.</param>
    /// <returns>The look, named after the file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cube"/> is <see langword="null"/>.</exception>
    public static ColorLook FromCube(LookPlacement placement, CubeLut cube, LutInterpolation interpolation = LutInterpolation.Tetrahedral)
        => new(cube?.Name ?? "LUT", placement, LutChain.StagesOf(cube, interpolation));

    /// <inheritdoc/>
    public override string ToString() => $"{this.Name} ({this.Placement})";
}

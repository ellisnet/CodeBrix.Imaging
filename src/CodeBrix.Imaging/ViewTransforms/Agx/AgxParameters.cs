using System;

namespace CodeBrix.Imaging.ViewTransforms.Agx;

/// <summary>
/// The tunable parameters of the built-in AgX view transform. Every colour matrix and the tone curve are derived from
/// these values at run time; the defaults were fitted so the result closely matches the AgX view of current Blender
/// releases (it is close, not bit-exact).
/// </summary>
/// <remarks>
/// Per-pixel stages: Rec.709 to Rec.2020; the inset matrix (each Rec.2020 primary pulled toward white by its inset
/// amount and rotated about white in the CIE xy plane); log2 encoding of each channel between
/// <see cref="MinExposure"/> and <see cref="MaxExposure"/> stops around <see cref="MiddleGrey"/>, normalised to 0..1;
/// an optional log-domain look; a per-channel sigmoid through the pivot (<see cref="PivotExposure"/>,
/// <see cref="PivotOutput"/>) with the given <see cref="Slope"/>, toe and shoulder powers; linearisation with
/// <see cref="CurveExponent"/>; partial restoration of the hue each pixel had before the curve
/// (<see cref="HueRestoration"/>); the outset matrix (the inverse of an inset built from the outset amounts and
/// rotations); conversion to the display primaries; display encoding.
/// </remarks>
public sealed record AgxParameters
{
    /// <summary>Gets the default (fitted) parameters.</summary>
    public static AgxParameters Default { get; } = new();

    /// <summary>Gets the scene-linear value the log encoding is centred on. The default is 0.18.</summary>
    public float MiddleGrey { get; init; } = 0.18f;

    /// <summary>Gets the black end of the log encoding, in stops relative to <see cref="MiddleGrey"/>.</summary>
    public float MinExposure { get; init; } = -10.4132f;

    /// <summary>Gets the white end of the log encoding, in stops relative to <see cref="MiddleGrey"/>.</summary>
    public float MaxExposure { get; init; } = 6.61027f;

    /// <summary>Gets the position of the curve pivot, in stops relative to <see cref="MiddleGrey"/>.</summary>
    public float PivotExposure { get; init; } = -0.0370274f;

    /// <summary>Gets the curve output at the pivot (before linearisation), between 0 and 1.</summary>
    public float PivotOutput { get; init; } = 0.500400f;

    /// <summary>Gets the slope of the curve at the pivot, in output units per normalised log unit.</summary>
    public float Slope { get; init; } = 2.43118f;

    /// <summary>Gets the power of the toe (below the pivot); larger values give a sharper toe.</summary>
    public float ToePower { get; init; } = 1.46410f;

    /// <summary>Gets the power of the shoulder (above the pivot); larger values give a sharper shoulder.</summary>
    public float ShoulderPower { get; init; } = 1.53930f;

    /// <summary>Gets the exponent that linearises the curve output before the outset matrix.</summary>
    public float CurveExponent { get; init; } = 2.52420f;

    /// <summary>Gets how far the red primary is pulled toward white by the inset (0 = not at all, 1 = to white).</summary>
    public float InsetRed { get; init; } = 0.356947f;

    /// <summary>Gets how far the green primary is pulled toward white by the inset.</summary>
    public float InsetGreen { get; init; } = 0.316194f;

    /// <summary>Gets how far the blue primary is pulled toward white by the inset.</summary>
    public float InsetBlue { get; init; } = 0.174029f;

    /// <summary>Gets the inset rotation of the red primary about white, in degrees (counter-clockwise in CIE xy).</summary>
    public float InsetRotationRed { get; init; } = 3.42928f;

    /// <summary>Gets the inset rotation of the green primary about white, in degrees.</summary>
    public float InsetRotationGreen { get; init; } = -1.45441f;

    /// <summary>Gets the inset rotation of the blue primary about white, in degrees.</summary>
    public float InsetRotationBlue { get; init; } = -3.13607f;

    /// <summary>Gets the red amount of the inset whose inverse forms the outset matrix.</summary>
    public float OutsetRed { get; init; } = 0.337971f;

    /// <summary>Gets the green amount of the inset whose inverse forms the outset matrix.</summary>
    public float OutsetGreen { get; init; } = 0.301218f;

    /// <summary>Gets the blue amount of the inset whose inverse forms the outset matrix.</summary>
    public float OutsetBlue { get; init; } = -0.0229887f;

    /// <summary>Gets the red rotation, in degrees, of the inset whose inverse forms the outset matrix.</summary>
    public float OutsetRotationRed { get; init; } = 1.49226f;

    /// <summary>Gets the green rotation, in degrees, of the inset whose inverse forms the outset matrix.</summary>
    public float OutsetRotationGreen { get; init; } = -0.194025f;

    /// <summary>Gets the blue rotation, in degrees, of the inset whose inverse forms the outset matrix.</summary>
    public float OutsetRotationBlue { get; init; } = -0.0918503f;

    /// <summary>
    /// Gets how much of the hue each pixel had before the per-channel curve is restored after it (0 = none, 1 = all),
    /// leaving lightness and chroma as the curve made them.
    /// </summary>
    public float HueRestoration { get; init; } = 0.594510f;

    /// <summary>Checks that the parameters describe a valid, monotonic transform.</summary>
    /// <exception cref="ArgumentException">A parameter is out of range or the curve cannot pass through its pivot with the given slope.</exception>
    public void Validate()
    {
        Check(float.IsFinite(this.MiddleGrey) && this.MiddleGrey > 0, nameof(this.MiddleGrey), "must be positive");
        Check(float.IsFinite(this.MinExposure) && float.IsFinite(this.MaxExposure) && this.MaxExposure > this.MinExposure, nameof(this.MaxExposure), "must be greater than MinExposure");
        Check(this.PivotExposure > this.MinExposure && this.PivotExposure < this.MaxExposure, nameof(this.PivotExposure), "must lie between MinExposure and MaxExposure");
        Check(this.PivotOutput > 0 && this.PivotOutput < 1, nameof(this.PivotOutput), "must lie between 0 and 1");
        Check(this.ToePower > 0 && float.IsFinite(this.ToePower), nameof(this.ToePower), "must be positive");
        Check(this.ShoulderPower > 0 && float.IsFinite(this.ShoulderPower), nameof(this.ShoulderPower), "must be positive");
        Check(this.CurveExponent > 0 && float.IsFinite(this.CurveExponent), nameof(this.CurveExponent), "must be positive");
        Check(this.HueRestoration >= 0 && this.HueRestoration <= 1, nameof(this.HueRestoration), "must lie between 0 and 1");
        double px = this.PivotPosition;
        Check(this.Slope * (1 - px) > 1 - this.PivotOutput && this.Slope * px > this.PivotOutput, nameof(this.Slope), "is too small for the curve to reach 0 and 1 from the pivot");
        foreach (float a in new[] { this.InsetRed, this.InsetGreen, this.InsetBlue, this.OutsetRed, this.OutsetGreen, this.OutsetBlue })
        {
            Check(a > -1 && a < 1 && float.IsFinite(a), "Inset/Outset amounts", "must lie between -1 and 1");
        }

        foreach (float r in new[] { this.InsetRotationRed, this.InsetRotationGreen, this.InsetRotationBlue, this.OutsetRotationRed, this.OutsetRotationGreen, this.OutsetRotationBlue })
        {
            Check(float.IsFinite(r), "Inset/Outset rotations", "must be finite");
        }
    }

    /// <summary>Gets the pivot position on the normalised (0..1) log axis.</summary>
    internal double PivotPosition => ((double)this.PivotExposure - this.MinExposure) / ((double)this.MaxExposure - this.MinExposure);

    private static void Check(bool ok, string name, string message)
    {
        if (!ok)
        {
            throw new ArgumentException($"AgX parameter {name} {message}.", name);
        }
    }
}

using System;
using System.Globalization;
using CodeBrix.Imaging.ViewTransforms.Internal;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A chain stage applying an ASC CDL style grade: per channel x = max(x * Slope + Offset, 0) ^ Power, then
/// Saturation about the Rec.709-weighted luma (0.2126, 0.7152, 0.0722). This is the same operation as
/// <see cref="Agx.AgxLook"/>, here usable anywhere in a chain or as a <see cref="Looks.ColorLook"/>.
/// </summary>
/// <remarks>
/// Unlike the display-referred form of the ASC CDL, values are not clamped at 1, so the grade also works on
/// scene-linear and log-encoded data. Saturation above 1 can push a channel below 0; a following stage (or, for a
/// pre-transform look, the look wrapper) handles that.
/// </remarks>
public sealed class CdlStage : LutChainStage
{
    private const float LumaR = 0.2126f;
    private const float LumaG = 0.7152f;
    private const float LumaB = 0.0722f;

    private readonly float[] slope;
    private readonly float[] offset;
    private readonly float[] power;

    /// <summary>Creates a grade with the same slope, offset and power on every channel.</summary>
    /// <param name="slope">The multiplier. The default is 1.</param>
    /// <param name="offset">The value added after the slope. The default is 0.</param>
    /// <param name="power">The exponent applied after slope and offset; must be positive. The default is 1.</param>
    /// <param name="saturation">The saturation applied last; 1 leaves colour unchanged, 0 removes it. The default is 1.</param>
    /// <exception cref="ArgumentException">A value is not finite, or <paramref name="power"/> is not positive.</exception>
    public CdlStage(float slope = 1f, float offset = 0f, float power = 1f, float saturation = 1f)
        : this(new[] { slope, slope, slope }, new[] { offset, offset, offset }, new[] { power, power, power }, saturation)
    {
    }

    /// <summary>Creates a grade with its own slope, offset and power per channel.</summary>
    /// <param name="slope">Red, green and blue multipliers.</param>
    /// <param name="offset">Red, green and blue offsets.</param>
    /// <param name="power">Red, green and blue exponents; each must be positive.</param>
    /// <param name="saturation">The saturation applied last.</param>
    /// <exception cref="ArgumentException">A span does not hold three values, a value is not finite, or a power is not positive.</exception>
    public CdlStage(ReadOnlySpan<float> slope, ReadOnlySpan<float> offset, ReadOnlySpan<float> power, float saturation)
    {
        this.slope = Copy(slope, nameof(slope));
        this.offset = Copy(offset, nameof(offset));
        this.power = Copy(power, nameof(power));
        foreach (float p in this.power)
        {
            if (!(p > 0f))
            {
                throw new ArgumentException("Every CDL power must be positive.", nameof(power));
            }
        }

        if (!float.IsFinite(saturation))
        {
            throw new ArgumentException("The CDL saturation must be finite.", nameof(saturation));
        }

        this.Saturation = saturation;
    }

    /// <summary>Gets the red, green and blue slopes.</summary>
    public ReadOnlySpan<float> Slope => this.slope;

    /// <summary>Gets the red, green and blue offsets.</summary>
    public ReadOnlySpan<float> Offset => this.offset;

    /// <summary>Gets the red, green and blue powers.</summary>
    public ReadOnlySpan<float> Power => this.power;

    /// <summary>Gets the saturation.</summary>
    public float Saturation { get; }

    /// <summary>Gets a value indicating whether slope, offset and power are the same on all three channels.</summary>
    public bool IsUniform => Same(this.slope) && Same(this.offset) && Same(this.power);

    /// <inheritdoc/>
    public override string Name => this.IsUniform
        ? string.Format(CultureInfo.InvariantCulture, "CDL (slope {0:0.####}, offset {1:0.####}, power {2:0.####}, saturation {3:0.####})", this.slope[0], this.offset[0], this.power[0], this.Saturation)
        : string.Format(CultureInfo.InvariantCulture, "CDL (per-channel, saturation {0:0.####})", this.Saturation);

    /// <inheritdoc/>
    internal override void Apply(Span<float> red, Span<float> green, Span<float> blue)
    {
        SlopeOffsetPower(red, this.slope[0], this.offset[0], this.power[0]);
        SlopeOffsetPower(green, this.slope[1], this.offset[1], this.power[1]);
        SlopeOffsetPower(blue, this.slope[2], this.offset[2], this.power[2]);
        float sat = this.Saturation;
        if (sat == 1f)
        {
            return;
        }

        for (int i = 0; i < red.Length; i++)
        {
            float luma = ((LumaR * red[i]) + (LumaG * green[i])) + (LumaB * blue[i]);
            red[i] = luma + (sat * (red[i] - luma));
            green[i] = luma + (sat * (green[i] - luma));
            blue[i] = luma + (sat * (blue[i] - luma));
        }
    }

    private static void SlopeOffsetPower(Span<float> plane, float s, float o, float p)
    {
        for (int i = 0; i < plane.Length; i++)
        {
            float x = (plane[i] * s) + o;
            x = x > 0f ? x : 0f;
            plane[i] = p == 1f ? x : FastMath.Pow(x, p);
        }
    }

    private static float[] Copy(ReadOnlySpan<float> values, string name)
    {
        if (values.Length != 3)
        {
            throw new ArgumentException("A per-channel CDL value needs three numbers (red, green, blue).", name);
        }

        foreach (float v in values)
        {
            if (!float.IsFinite(v))
            {
                throw new ArgumentException("CDL values must be finite.", name);
            }
        }

        return values.ToArray();
    }

    private static bool Same(float[] v) => v[0] == v[1] && v[0] == v[2];
}

using System;
using System.Globalization;
using System.Numerics;
using CodeBrix.Imaging.ViewTransforms.Internal;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A chain stage that encodes scene-linear values logarithmically (or decodes them again), so that a lookup table
/// that follows it can cover a high-dynamic-range input. Forward: x = (log2(v / MiddleGrey) - MinExposure) /
/// (MaxExposure - MinExposure), clamped to 0..1, per channel. Inverse: v = MiddleGrey * 2^(MinExposure + x *
/// (MaxExposure - MinExposure)), with x clamped to 0..1 first.
/// </summary>
/// <remarks>
/// <para>
/// A 3-D lookup table indexes its input over a fixed domain (normally 0 to 1), so a bare table applied to
/// scene-linear data clips everything above 1.0. Put this stage before the table, and build the table for the
/// shaped (0..1) values, to keep the range from <see cref="LinearMinimum"/> to <see cref="LinearMaximum"/>.
/// </para>
/// <para>
/// Values at or below <see cref="LinearMinimum"/> (including 0 and NaN) encode to 0; values at or above
/// <see cref="LinearMaximum"/> encode to 1.
/// </para>
/// </remarks>
public sealed class Log2ShaperStage : LutChainStage
{
    private readonly float scale;
    private readonly float offset;
    private readonly float range;
    private readonly float logGreyPlusMin;

    /// <summary>Creates the stage.</summary>
    /// <param name="middleGrey">The scene-linear value the stop range is measured from; must be positive. The default is 0.18.</param>
    /// <param name="minExposure">The stop (relative to <paramref name="middleGrey"/>) that encodes to 0. The default is -10.</param>
    /// <param name="maxExposure">The stop that encodes to 1; must be above <paramref name="minExposure"/>. The default is +6.5.</param>
    /// <param name="inverse"><see langword="true"/> to decode shaped values back to scene-linear values instead.</param>
    /// <exception cref="ArgumentException">
    /// A value is not finite, <paramref name="middleGrey"/> is not positive, <paramref name="maxExposure"/> is not above
    /// <paramref name="minExposure"/>, or the linear range falls outside what single-precision numbers can hold.
    /// </exception>
    public Log2ShaperStage(float middleGrey = 0.18f, float minExposure = -10f, float maxExposure = 6.5f, bool inverse = false)
    {
        if (!float.IsFinite(middleGrey) || !(middleGrey > 0f))
        {
            throw new ArgumentException("The middle grey of a log2 shaper must be a positive number.", nameof(middleGrey));
        }

        if (!float.IsFinite(minExposure) || !float.IsFinite(maxExposure) || !(maxExposure > minExposure))
        {
            throw new ArgumentException("A log2 shaper needs finite stops with MaxExposure above MinExposure.", nameof(maxExposure));
        }

        double lo = middleGrey * Math.Pow(2.0, minExposure);
        double hi = middleGrey * Math.Pow(2.0, maxExposure);
        if (lo < 1e-30 || hi > 1e30)
        {
            throw new ArgumentException("The linear range of a log2 shaper must lie between 1e-30 and 1e30.", nameof(minExposure));
        }

        this.MiddleGrey = middleGrey;
        this.MinExposure = minExposure;
        this.MaxExposure = maxExposure;
        this.IsInverse = inverse;
        this.LinearMinimum = (float)lo;
        this.LinearMaximum = (float)hi;

        double r = (double)maxExposure - minExposure;
        this.range = (float)r;
        this.scale = (float)(1.0 / r);
        this.offset = (float)(-(Math.Log2(middleGrey) + minExposure) / r);
        this.logGreyPlusMin = (float)(Math.Log2(middleGrey) + minExposure);
    }

    /// <summary>Gets the scene-linear value the stop range is measured from.</summary>
    public float MiddleGrey { get; }

    /// <summary>Gets the stop, relative to <see cref="MiddleGrey"/>, that encodes to 0.</summary>
    public float MinExposure { get; }

    /// <summary>Gets the stop, relative to <see cref="MiddleGrey"/>, that encodes to 1.</summary>
    public float MaxExposure { get; }

    /// <summary>Gets a value indicating whether the stage decodes shaped values to scene-linear values.</summary>
    public bool IsInverse { get; }

    /// <summary>Gets the scene-linear value that encodes to 0: MiddleGrey * 2^MinExposure.</summary>
    public float LinearMinimum { get; }

    /// <summary>Gets the scene-linear value that encodes to 1: MiddleGrey * 2^MaxExposure.</summary>
    public float LinearMaximum { get; }

    /// <inheritdoc/>
    public override string Name => string.Format(
        CultureInfo.InvariantCulture,
        "{0}log2 shaper ({1:+0.###;-0.###;0} to {2:+0.###;-0.###;0} stops around {3:0.####})",
        this.IsInverse ? "inverse " : string.Empty,
        this.MinExposure,
        this.MaxExposure,
        this.MiddleGrey);

    /// <summary>Creates the stage that undoes this one (decode for an encoder, encode for a decoder).</summary>
    /// <returns>The inverse stage over the same range.</returns>
    public Log2ShaperStage CreateInverse() => new(this.MiddleGrey, this.MinExposure, this.MaxExposure, !this.IsInverse);

    /// <summary>Encodes one scene-linear value to the shaped 0..1 axis, whatever <see cref="IsInverse"/> says.</summary>
    /// <param name="linear">The scene-linear value.</param>
    /// <returns>The shaped value, 0 to 1.</returns>
    public float Encode(float linear)
    {
        float v = linear > this.LinearMinimum ? linear : this.LinearMinimum;
        float x = (FastMath.Log2(v) * this.scale) + this.offset;
        x = x > 0f ? x : 0f;
        return x < 1f ? x : 1f;
    }

    /// <summary>Decodes one shaped value back to scene-linear, whatever <see cref="IsInverse"/> says.</summary>
    /// <param name="shaped">The shaped value; clamped to 0..1.</param>
    /// <returns>The scene-linear value.</returns>
    public float Decode(float shaped)
    {
        float x = shaped > 0f ? (shaped < 1f ? shaped : 1f) : 0f;
        return FastMath.Exp2(this.logGreyPlusMin + (x * this.range));
    }

    /// <inheritdoc/>
    internal override void Apply(Span<float> red, Span<float> green, Span<float> blue)
    {
        if (this.IsInverse)
        {
            this.DecodePlane(red);
            this.DecodePlane(green);
            this.DecodePlane(blue);
        }
        else
        {
            this.EncodePlane(red);
            this.EncodePlane(green);
            this.EncodePlane(blue);
        }
    }

    private void EncodePlane(Span<float> plane)
    {
        int i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            Vector<float> floor = new(this.LinearMinimum), s = new(this.scale), o = new(this.offset), zero = Vector<float>.Zero, one = Vector<float>.One;
            for (; i <= plane.Length - w; i += w)
            {
                Vector<float> v = FastMath.Max(new Vector<float>(plane.Slice(i)), floor);
                Vector<float> x = (FastMath.Log2(v) * s) + o;
                FastMath.Min(FastMath.Max(x, zero), one).CopyTo(plane.Slice(i));
            }
        }

        for (; i < plane.Length; i++)
        {
            plane[i] = this.Encode(plane[i]);
        }
    }

    private void DecodePlane(Span<float> plane)
    {
        int i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int w = Vector<float>.Count;
            Vector<float> zero = Vector<float>.Zero, one = Vector<float>.One, start = new(this.logGreyPlusMin), r = new(this.range);
            for (; i <= plane.Length - w; i += w)
            {
                Vector<float> x = FastMath.Min(FastMath.Max(new Vector<float>(plane.Slice(i)), zero), one);
                FastMath.Exp2(start + (x * r)).CopyTo(plane.Slice(i));
            }
        }

        for (; i < plane.Length; i++)
        {
            plane[i] = this.Decode(plane[i]);
        }
    }
}

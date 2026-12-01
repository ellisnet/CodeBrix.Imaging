using System;
using CodeBrix.Imaging.ViewTransforms.Internal;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A chain stage that encodes linear Rec.709 colour for a display (or decodes it again):
/// <see cref="DisplayEncoding.Srgb"/> clamps to 0..1 and applies the piecewise sRGB transfer function
/// (IEC 61966-2-1); <see cref="DisplayEncoding.DisplayP3"/> first converts to Display P3 primaries, then does the
/// same. Decoding reverses the curve (and the primaries conversion).
/// </summary>
/// <remarks>
/// Use it at the end of a chain whose last table produces display-linear values, or decode before a table that
/// expects linear input. The chain's own <see cref="LutChain.OutputEncoding"/> must still be set to match.
/// </remarks>
public sealed class DisplayEncodingStage : LutChainStage
{
    private readonly float[] toDisplay;
    private readonly float[] fromDisplay;

    /// <summary>Creates the stage.</summary>
    /// <param name="encoding"><see cref="DisplayEncoding.Srgb"/> (the default) or <see cref="DisplayEncoding.DisplayP3"/>.</param>
    /// <param name="decode"><see langword="true"/> to decode display-encoded values back to linear Rec.709.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="encoding"/> is neither sRGB nor Display P3.</exception>
    public DisplayEncodingStage(DisplayEncoding encoding = DisplayEncoding.Srgb, bool decode = false)
    {
        if (encoding == DisplayEncoding.DisplayP3)
        {
            Matrix3 m = ColorMath.Conversion(RgbPrimaries.Rec709, RgbPrimaries.DisplayP3);
            this.toDisplay = m.ToRowMajorFloats();
            this.fromDisplay = m.Invert().ToRowMajorFloats();
        }
        else if (encoding != DisplayEncoding.Srgb)
        {
            throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "A display-encoding stage encodes for sRGB or Display P3 only.");
        }

        this.Encoding = encoding;
        this.IsDecode = decode;
    }

    /// <summary>Gets the display encoding.</summary>
    public DisplayEncoding Encoding { get; }

    /// <summary>Gets a value indicating whether the stage decodes rather than encodes.</summary>
    public bool IsDecode { get; }

    /// <inheritdoc/>
    public override string Name => (this.IsDecode ? "decode " : "encode ") + (this.Encoding == DisplayEncoding.Srgb ? "sRGB" : "Display P3");

    /// <inheritdoc/>
    internal override void Apply(Span<float> red, Span<float> green, Span<float> blue)
    {
        if (this.IsDecode)
        {
            for (int i = 0; i < red.Length; i++)
            {
                red[i] = Decode(red[i]);
                green[i] = Decode(green[i]);
                blue[i] = Decode(blue[i]);
            }

            if (this.fromDisplay != null)
            {
                Multiply(this.fromDisplay, red, green, blue);
            }

            return;
        }

        if (this.toDisplay != null)
        {
            Multiply(this.toDisplay, red, green, blue);
        }

        for (int i = 0; i < red.Length; i++)
        {
            red[i] = FastMath.SrgbEncode(Clamp01(red[i]));
            green[i] = FastMath.SrgbEncode(Clamp01(green[i]));
            blue[i] = FastMath.SrgbEncode(Clamp01(blue[i]));
        }
    }

    private static float Decode(float v) => (float)FastMath.SrgbDecode(Clamp01(v));

    private static float Clamp01(float v) => v > 0f ? (v < 1f ? v : 1f) : 0f;

    private static void Multiply(float[] m, Span<float> red, Span<float> green, Span<float> blue)
    {
        for (int i = 0; i < red.Length; i++)
        {
            float r = red[i], g = green[i], b = blue[i];
            red[i] = ((m[0] * r) + (m[1] * g)) + (m[2] * b);
            green[i] = ((m[3] * r) + (m[4] * g)) + (m[5] * b);
            blue[i] = ((m[6] * r) + (m[7] * g)) + (m[8] * b);
        }
    }
}

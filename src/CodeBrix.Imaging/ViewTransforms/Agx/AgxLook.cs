using System;

namespace CodeBrix.Imaging.ViewTransforms.Agx;

/// <summary>
/// A grade applied inside the AgX transform, in its log domain (after the log encoding, before the curve), as an
/// ASC CDL style slope / offset / power / saturation operation: x = max(x * Slope + Offset, 0) ^ Power, then
/// saturation about the Rec.709-weighted luma. In the log domain Slope acts as contrast, Power bends the tone scale
/// and Saturation scales the colourfulness.
/// </summary>
public sealed record AgxLook
{
    /// <summary>Gets the identity look (no grade).</summary>
    public static AgxLook None { get; } = new() { Name = "None" };

    /// <summary>
    /// Gets a punchier look: darker mid-tones with more contrast. Its values were fitted to the look of the same name
    /// in current Blender releases (close, not exact).
    /// </summary>
    public static AgxLook Punchy { get; } = new()
    {
        Name = "Punchy",
        Slope = 1.21418f,
        Offset = -0.275211f,
        Power = 0.761034f,
        Saturation = 0.981447f,
    };

    /// <summary>Gets the name recorded in the transform description. The default is "Custom".</summary>
    public string Name { get; init; } = "Custom";

    /// <summary>Gets the multiplier applied to the log-encoded value. The default is 1.</summary>
    public float Slope { get; init; } = 1f;

    /// <summary>Gets the offset added to the log-encoded value after <see cref="Slope"/>. The default is 0.</summary>
    public float Offset { get; init; }

    /// <summary>Gets the power applied after slope and offset; must be positive. The default is 1.</summary>
    public float Power { get; init; } = 1f;

    /// <summary>Gets the saturation applied last; 1 leaves colour unchanged, 0 removes it. The default is 1.</summary>
    public float Saturation { get; init; } = 1f;

    /// <summary>Gets a value indicating whether the look leaves every value unchanged.</summary>
    public bool IsIdentity => this.Slope == 1f && this.Offset == 0f && this.Power == 1f && this.Saturation == 1f;

    /// <summary>Checks the values.</summary>
    /// <exception cref="ArgumentException">A value is not finite, or <see cref="Power"/> is not positive.</exception>
    public void Validate()
    {
        if (!float.IsFinite(this.Slope) || !float.IsFinite(this.Offset) || !float.IsFinite(this.Saturation))
        {
            throw new ArgumentException("AgX look values must be finite.");
        }

        if (!(this.Power > 0) || !float.IsFinite(this.Power))
        {
            throw new ArgumentException("AgX look Power must be positive.", nameof(this.Power));
        }
    }
}

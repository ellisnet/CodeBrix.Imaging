using System;
using System.Globalization;

namespace CodeBrix.Imaging.Fonts;

/// <summary>
/// One variation axis of a variable font, as its <c>fvar</c> table defines it: the tag, the display name, and the
/// smallest, default and largest value in the axis's own (user-space) units.
/// </summary>
public sealed class FontVariationAxis
{
    internal FontVariationAxis(string tag, string name, float minValue, float defaultValue, float maxValue,
        bool isHidden)
    {
        Tag = tag;
        Name = name;
        MinValue = minValue;
        DefaultValue = defaultValue;
        MaxValue = maxValue;
        IsHidden = isHidden;
    }

    /// <summary>Gets the axis tag, such as <c>"wght"</c>.</summary>
    public string Tag { get; }

    /// <summary>Gets the axis name from the font's <c>name</c> table (for example "Weight"); the tag when the font names none.</summary>
    public string Name { get; }

    /// <summary>Gets the smallest value the axis takes.</summary>
    public float MinValue { get; }

    /// <summary>Gets the value of the font's default instance: what a font used without a value for this axis is drawn at.</summary>
    public float DefaultValue { get; }

    /// <summary>Gets the largest value the axis takes.</summary>
    public float MaxValue { get; }

    /// <summary>Gets a value indicating whether the font asks for the axis to be kept out of user interfaces.</summary>
    public bool IsHidden { get; }

    /// <summary>Clamps a value to the axis range, as the font does with any requested value.</summary>
    /// <param name="value">A value in the axis's units.</param>
    /// <returns>The value limited to <see cref="MinValue"/> .. <see cref="MaxValue"/>.</returns>
    public float Clamp(float value) => Math.Clamp(value, MinValue, MaxValue);

    /// <summary>Formats the axis as <c>wght 100..900 (default 400)</c>.</summary>
    /// <returns>The tag, range and default.</returns>
    public override string ToString()
        => string.Format(CultureInfo.InvariantCulture, "{0} {1}..{2} (default {3})", Tag, MinValue, MaxValue,
            DefaultValue);
}

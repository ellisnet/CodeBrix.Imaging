using System;
using System.Globalization;

namespace CodeBrix.Imaging.Fonts;

/// <summary>
/// One axis value of a variable font: the axis's four-character tag and a value in the axis's own (user-space)
/// units - the numbers a font's documentation and CSS <c>font-variation-settings</c> use, such as a weight of 700
/// or a width of 87.5. Pass a set of these to
/// <see cref="Font(FontFamily, float, FontStyle, System.Collections.Generic.IEnumerable{FontVariation})"/> or
/// <see cref="Font(Font, System.Collections.Generic.IEnumerable{FontVariation})"/> to get that instance of the font.
/// </summary>
/// <remarks>
/// The registered axes are <c>wght</c> (weight), <c>wdth</c> (width), <c>slnt</c> (slant), <c>ital</c> (italic)
/// and <c>opsz</c> (optical size); a font may define axes of its own (tags in capitals).
/// <see cref="Font.VariationAxes"/> lists the axes a font has, with their ranges.
/// </remarks>
public readonly struct FontVariation : IEquatable<FontVariation>
{
    /// <summary>
    /// Creates an axis value.
    /// </summary>
    /// <param name="tag">The axis tag: exactly four printable ASCII characters, such as <c>"wght"</c>.</param>
    /// <param name="value">The value on that axis, in the axis's own units.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="tag"/> is null, not four characters long, or contains a character outside printable ASCII;
    /// or <paramref name="value"/> is not a finite number.
    /// </exception>
    public FontVariation(string tag, float value)
    {
        if (tag is null || tag.Length != 4)
            throw new ArgumentException("A variation axis tag is exactly four characters, such as \"wght\".", nameof(tag));

        foreach (var c in tag)
            if (c < 0x20 || c > 0x7E)
                throw new ArgumentException("A variation axis tag uses printable ASCII characters only.", nameof(tag));

        if (!float.IsFinite(value))
            throw new ArgumentException("A variation axis value must be a finite number.", nameof(value));

        Tag = tag;
        Value = value;
    }

    /// <summary>Gets the axis tag, such as <c>"wght"</c>.</summary>
    public string Tag { get; }

    /// <summary>Gets the value on the axis, in the axis's own units.</summary>
    public float Value { get; }

    /// <summary>A value on the weight axis (<c>wght</c>): 400 is regular, 700 bold.</summary>
    /// <param name="value">The weight.</param>
    /// <returns>The axis value.</returns>
    public static FontVariation Weight(float value) => new("wght", value);

    /// <summary>A value on the width axis (<c>wdth</c>), in percent of the normal width.</summary>
    /// <param name="value">The width, in percent.</param>
    /// <returns>The axis value.</returns>
    public static FontVariation Width(float value) => new("wdth", value);

    /// <summary>A value on the slant axis (<c>slnt</c>), in degrees (negative leans right).</summary>
    /// <param name="value">The slant angle, in degrees.</param>
    /// <returns>The axis value.</returns>
    public static FontVariation Slant(float value) => new("slnt", value);

    /// <summary>A value on the italic axis (<c>ital</c>): 0 upright, 1 italic.</summary>
    /// <param name="value">The italic value.</param>
    /// <returns>The axis value.</returns>
    public static FontVariation Italic(float value) => new("ital", value);

    /// <summary>A value on the optical size axis (<c>opsz</c>), in points.</summary>
    /// <param name="value">The optical size, in points.</param>
    /// <returns>The axis value.</returns>
    public static FontVariation OpticalSize(float value) => new("opsz", value);

    /// <summary>Compares two axis values for equality.</summary>
    /// <param name="left">The value on the left side of the operand.</param>
    /// <param name="right">The value on the right side of the operand.</param>
    /// <returns>True when both have the same tag and value.</returns>
    public static bool operator ==(FontVariation left, FontVariation right) => left.Equals(right);

    /// <summary>Compares two axis values for inequality.</summary>
    /// <param name="left">The value on the left side of the operand.</param>
    /// <param name="right">The value on the right side of the operand.</param>
    /// <returns>True when the tags or values differ.</returns>
    public static bool operator !=(FontVariation left, FontVariation right) => !left.Equals(right);

    /// <inheritdoc />
    public bool Equals(FontVariation other) => string.Equals(Tag, other.Tag, StringComparison.Ordinal) && Value.Equals(other.Value);

    /// <inheritdoc />
    public override bool Equals(object obj) => obj is FontVariation other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Tag, Value);

    /// <summary>Formats the value as <c>wght=700</c>.</summary>
    /// <returns>The tag and value.</returns>
    public override string ToString() => Tag + "=" + Value.ToString(CultureInfo.InvariantCulture);
}

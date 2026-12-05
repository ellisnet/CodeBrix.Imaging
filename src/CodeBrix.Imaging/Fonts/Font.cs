// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using CodeBrix.Imaging.Fonts.Unicode;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;

namespace CodeBrix.Imaging.Fonts;

//was previously: namespace SixLabors.Fonts;

/// <summary>
///     Defines a particular format for text, including font face, size, and style attributes.
///     This class cannot be inherited.
/// </summary>
public sealed class Font
{
    private readonly Lazy<string> _fontName;
    private readonly Lazy<FontMetrics> _metrics;
    private readonly Lazy<FontMetrics> _baseMetrics;
    private readonly FontVariation[] _variations;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class.
    /// </summary>
    /// <param name="family">The font family.</param>
    /// <param name="size">The size of the font in PT units.</param>
    public Font(FontFamily family, float size)
        : this(family, size, FontStyle.Regular) { }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class from an installed
    ///     system font family name.
    /// </summary>
    /// <param name="name">The name of an installed font family.</param>
    /// <param name="size">The size of the font in PT units.</param>
    /// <param name="style">The font style.</param>
    /// <exception cref="ArgumentException"><paramref name="name" /> is null, empty or whitespace.</exception>
    /// <exception cref="FontFamilyNotFoundException">No installed font family matches <paramref name="name" />.</exception>
    public Font(string name, float size, FontStyle style)
        : this(FontHelper.GetFontByName(name), size, style) { }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class.
    /// </summary>
    /// <param name="family">The font family.</param>
    /// <param name="size">The size of the font in PT units.</param>
    /// <param name="style">The font style.</param>
    public Font(FontFamily family, float size, FontStyle style)
        : this(family, size, style, (FontVariation[])null) { }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class at a variation instance of a variable font:
    ///     outlines, metrics, measuring, layout and shaping all use the instance.
    /// </summary>
    /// <param name="family">The font family.</param>
    /// <param name="size">The size of the font in PT units.</param>
    /// <param name="style">The font style.</param>
    /// <param name="variations">
    ///     The axis values, in each axis's own units (such as <c>FontVariation.Weight(700)</c>). A value outside an
    ///     axis's range is clamped to it, a tag the font has no axis for is ignored, and a later value for the same
    ///     tag wins. Axes left out keep their default. A font that is not variable, or values that land on the
    ///     default instance, give exactly the font without variations. Null or empty means no variations.
    /// </param>
    public Font(FontFamily family, float size, FontStyle style, IEnumerable<FontVariation> variations)
        : this(family, size, style, variations?.ToArray()) { }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class at a variation instance of the prototype's
    ///     font, keeping its family, size and style. The values replace any the prototype had.
    /// </summary>
    /// <param name="prototype">The prototype.</param>
    /// <param name="variations">
    ///     The axis values (see <see cref="Font(FontFamily, float, FontStyle, IEnumerable{FontVariation})" />);
    ///     null or empty gives the font without variations.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="prototype" /> is null.</exception>
    public Font(Font prototype, IEnumerable<FontVariation> variations)
        : this(prototype?.Family ?? throw new ArgumentNullException(nameof(prototype)), prototype.Size,
            prototype.RequestedStyle, variations?.ToArray()) { }

    private Font(FontFamily family, float size, FontStyle style, FontVariation[] variations)
    {
        if (family == default)
            throw new ArgumentException("Cannot use the default value type instance to create a font.", nameof(family));

        Family = family;
        RequestedStyle = style;
        Size = size;
        _variations = variations is { Length: > 0 } ? variations : Array.Empty<FontVariation>();
        _baseMetrics = new Lazy<FontMetrics>(LoadInstanceInternal);
        _metrics = _variations.Length == 0
            ? _baseMetrics
            : new Lazy<FontMetrics>(() => _baseMetrics.Value?.CreateVariationInstance(_variations));
        _fontName = new Lazy<string>(LoadFontName);
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class.
    /// </summary>
    /// <param name="prototype">The prototype.</param>
    /// <param name="style">The font style.</param>
    public Font(Font prototype, FontStyle style)
        : this(prototype?.Family ?? throw new ArgumentNullException(nameof(prototype)), prototype.Size, style,
            prototype._variations) { }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class.
    /// </summary>
    /// <param name="prototype">The prototype.</param>
    /// <param name="size">The size of the font in PT units.</param>
    /// <param name="style">The font style.</param>
    public Font(Font prototype, float size, FontStyle style)
        : this(prototype?.Family ?? throw new ArgumentNullException(nameof(prototype)), size, style,
            prototype._variations) { }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Font" /> class.
    /// </summary>
    /// <param name="prototype">The prototype.</param>
    /// <param name="size">The size of the font in PT units.</param>
    public Font(Font prototype, float size)
        : this(prototype.Family, size, prototype.RequestedStyle, prototype._variations) { }

    /// <summary>
    ///     Gets the family.
    /// </summary>
    public FontFamily Family { get; }

    /// <summary>
    ///     Gets the name.
    /// </summary>
    public string Name => _fontName.Value;

    /// <summary>
    ///     Gets the size of the font in PT units.
    /// </summary>
    public float Size { get; }

    /// <summary>
    ///     Gets the font metrics. For a font created with variation values these are the instance's metrics.
    /// </summary>
    public FontMetrics FontMetrics => _metrics.Value ?? throw new FontException("Font instance not found.");

    /// <summary>
    ///     Gets the axis values this font was created with, as given (before clamping); empty when it was created
    ///     without variations. <see cref="FontMetrics.Variations" /> holds the values actually applied.
    /// </summary>
    public IReadOnlyList<FontVariation> Variations => _variations;

    /// <summary>
    ///     Gets the variation axes of the font (tag, name, range, default), in the font's own order; empty for a
    ///     font that is not variable.
    /// </summary>
    /// <exception cref="InvalidFontFileException">The font's <c>fvar</c> table cannot be read.</exception>
    public IReadOnlyList<FontVariationAxis> VariationAxes => BaseMetrics.VariationAxes;

    /// <summary>
    ///     Gets the named instances of the font (such as "Bold"), each with the axis values that make it; empty
    ///     for a font that is not variable or names none.
    /// </summary>
    /// <exception cref="InvalidFontFileException">The font's <c>fvar</c> table cannot be read.</exception>
    public IReadOnlyList<FontNamedInstance> NamedInstances => BaseMetrics.NamedInstances;

    private FontMetrics BaseMetrics => _baseMetrics.Value ?? throw new FontException("Font instance not found.");

    /// <summary>
    ///     Gets a value indicating whether this <see cref="Font" /> is bold.
    /// </summary>
    public bool IsBold => (FontMetrics.Description.Style & FontStyle.Bold) == FontStyle.Bold;

    /// <summary>
    ///     Gets a value indicating whether this <see cref="Font" /> is italic.
    /// </summary>
    public bool IsItalic => (FontMetrics.Description.Style & FontStyle.Italic) == FontStyle.Italic;

    /// <summary>
    ///     Gets a value indicating whether this <see cref="Font" /> is underline.
    /// </summary>
    public bool IsUnderline =>
        false; //FontMetrics.Description.Style == FontStyle.Underline; //TODO: Underline not actually supported at this time

    /// <summary>
    ///     Gets a value indicating whether this <see cref="Font" /> is strikeout.
    /// </summary>
    public bool IsStrikeout =>
        false; //FontMetrics.Description.Style == FontStyle.Strikeout; //TODO: Strikeout not actually supported at this time

    /// <summary>
    ///     Gets a value indicating whether this <see cref="Font" /> is a color font.
    ///     Color fonts contain COLR/CPAL tables that define multi-colored glyphs.
    /// </summary>
    public bool IsColorFont => FontMetrics.IsColorFont;

    /// <summary>
    ///     Gets the color font format used by this <see cref="Font" />.
    ///     Returns <see cref="ColorFontFormat.None"/> for fonts without color glyph data.
    /// </summary>
    public ColorFontFormat ColorFormat => FontMetrics.ColorFontFormat;

    /// <summary>
    ///     Gets the requested style.
    /// </summary>
    internal FontStyle RequestedStyle { get; }

    /// <summary>
    ///     Gets the filesystem path to the font family source.
    /// </summary>
    /// <param name="path">
    ///     When this method returns, contains the filesystem path to the font family source,
    ///     if the path exists; otherwise, the default value for the type of the path parameter.
    ///     This parameter is passed uninitialized.
    /// </param>
    /// <returns>
    ///     <see langword="true" /> if the <see cref="Font" /> was created via a filesystem path; otherwise,
    ///     <see langword="false" />.
    /// </returns>
    public bool TryGetPath([NotNullWhen(true)] out string path)
    {
        if (this == default) FontsThrowHelper.ThrowDefaultInstance();

        if (BaseMetrics is FileFontMetrics fileMetrics)
        {
            path = fileMetrics.Path;
            return true;
        }

        path = null;
        return false;
    }

    /// <summary>
    ///     Gets the glyphs for the given codepoint.
    /// </summary>
    /// <param name="codePoint">The code point of the character.</param>
    /// <param name="support">Options for enabling color font support during layout and rendering.</param>
    /// <returns>Returns the glyph</returns>
    public IEnumerable<Glyph> GetGlyphs(CodePoint codePoint, ColorFontSupport support)
    {
        return GetGlyphs(codePoint, TextAttributes.None, support);
    }

    /// <summary>
    ///     Gets the metrics of one glyph by its id (for example a <see cref="ShapedGlyph.GlyphId" />), in font units:
    ///     advance width and height, side bearings, size and units per em. For a variation instance they are the
    ///     instance's metrics.
    /// </summary>
    /// <param name="glyphId">The glyph id; 0 is .notdef.</param>
    /// <param name="metrics">The glyph metrics, when the font has the glyph.</param>
    /// <returns>True when <paramref name="glyphId" /> is a glyph of this font.</returns>
    public bool TryGetGlyphMetrics(ushort glyphId, [NotNullWhen(true)] out GlyphMetrics metrics)
        => FontMetrics.TryCreateGlyphMetrics(glyphId, out metrics);

    /// <summary>
    ///     Draws the outline of one glyph by its id to a renderer, unhinted, at this font's size: BeginGlyph, then for
    ///     each contour BeginFigure / MoveTo / LineTo / QuadraticBezierTo (TrueType) or CubicBezierTo (CFF) /
    ///     EndFigure, then EndGlyph. Coordinates are pixels with y down, the glyph origin (pen position on the
    ///     baseline) at <paramref name="origin" />; the scale is <c>Size * dpi / (72 * UnitsPerEm)</c> pixels per
    ///     font unit, so a font of size <c>FontMetrics.UnitsPerEm</c> at 72 DPI draws in font units (y negated).
    ///     For a variation instance the instance's outline is drawn.
    /// </summary>
    /// <param name="glyphId">The glyph id; 0 is .notdef.</param>
    /// <param name="renderer">The renderer that receives the outline.</param>
    /// <param name="origin">The glyph origin, in pixels.</param>
    /// <param name="dpi">The resolution; at 72 one point is one pixel.</param>
    /// <returns>True when the glyph exists (its outline, possibly empty, was sent); false when it does not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="renderer" /> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="dpi" /> is not greater than zero.</exception>
    /// <remarks>
    ///     <see cref="GlyphRendererParameters.CodePoint" /> is U+FFFD (there is no source character), and
    ///     <see cref="GlyphRendererParameters.GlyphIndex" /> is <paramref name="glyphId" />. Colour layers are not
    ///     expanded: the glyph's own outline is drawn.
    /// </remarks>
    public bool RenderGlyphOutline(ushort glyphId, IGlyphRenderer renderer, Vector2 origin, float dpi)
    {
        if (renderer is null) throw new ArgumentNullException(nameof(renderer));
        if (!(dpi > 0)) throw new ArgumentOutOfRangeException(nameof(dpi), "The resolution must be greater than zero.");

        if (!FontMetrics.TryCreateGlyphMetrics(glyphId, out var metrics)) return false;

        var textRun = new TextRun { Start = 0, End = 1, Font = this };
        var clone = metrics.CloneForRendering(textRun, metrics.CodePoint);
        var options = new TextOptions(this) { Dpi = dpi, HintingMode = HintingMode.None };

        // GlyphMetrics.RenderTo multiplies the location by the DPI.
        clone.RenderTo(renderer, Size, origin / dpi, options);
        return true;
    }

    /// <summary>
    ///     Gets the glyphs for the given codepoint.
    /// </summary>
    /// <param name="codePoint">The code point of the character.</param>
    /// <param name="textAttributes">The text attributes to apply to the glyphs.</param>
    /// <param name="support">Options for enabling color font support during layout and rendering.</param>
    /// <returns>Returns the glyph</returns>
    public IEnumerable<Glyph> GetGlyphs(CodePoint codePoint, TextAttributes textAttributes, ColorFontSupport support)
    {
        TextRun textRun = new() { Start = 0, End = 1, Font = this, TextAttributes = textAttributes };
        foreach (var metrics in FontMetrics.GetGlyphMetrics(codePoint, support))
            yield return new Glyph(metrics.CloneForRendering(textRun, codePoint), Size);
    }

    private string LoadFontName()
    {
        return _metrics.Value?.Description.FontName(Family.Culture) ?? string.Empty;
    }

    private FontMetrics LoadInstanceInternal()
    {
        if (Family.TryGetMetrics(RequestedStyle, out var metrics)) return metrics;

        if (RequestedStyle.HasFlag(FontStyle.Italic))
            // Can't find style requested and they want one that's at least partial italic.
            // Try the regular italic.
            if (Family.TryGetMetrics(FontStyle.Italic, out metrics))
                return metrics;

        if (RequestedStyle.HasFlag(FontStyle.Bold))
            // Can't find style requested and they want one that's at least partial bold.
            // Try the regular bold.
            if (Family.TryGetMetrics(FontStyle.Bold, out metrics))
                return metrics;

        // Can't find style requested so let's just try returning the default.
        var styles = Family.GetAvailableStyles();
        var defaultStyle = styles.Contains(FontStyle.Regular)
            ? FontStyle.Regular
            : styles.First();

        Family.TryGetMetrics(defaultStyle, out metrics);
        return metrics;
    }
}
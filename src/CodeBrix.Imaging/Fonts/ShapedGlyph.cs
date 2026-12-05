using System.Numerics;
using CodeBrix.Imaging.Fonts.Unicode;

namespace CodeBrix.Imaging.Fonts;

/// <summary>
/// One positioned glyph of shaped text, as <see cref="TextShaper.ShapeText(string, TextOptions)"/> returns it: which
/// glyph of which font, where its origin is, how far it advances, and which character it came from.
/// </summary>
/// <remarks>
/// Positions and advances are in pixels (<see cref="TextOptions.Dpi"/>; at the default 72 DPI one point is one
/// pixel), unrounded, with y growing downwards - the same space <see cref="TextRenderer"/> draws in, so the glyph's
/// outline from <see cref="Font.RenderGlyphOutline"/> at (<see cref="X"/>, <see cref="Y"/>) lands exactly where
/// <see cref="TextRenderer"/> would draw it.
/// </remarks>
public readonly struct ShapedGlyph
{
    internal ShapedGlyph(
        Font font,
        ushort glyphId,
        float x,
        float y,
        float advanceX,
        float advanceY,
        float baselineY,
        int stringIndex,
        CodePoint codePoint,
        GlyphType glyphType,
        int lineIndex,
        Vector2 scale)
    {
        Font = font;
        GlyphId = glyphId;
        X = x;
        Y = y;
        AdvanceX = advanceX;
        AdvanceY = advanceY;
        BaselineY = baselineY;
        StringIndex = stringIndex;
        CodePoint = codePoint;
        GlyphType = glyphType;
        LineIndex = lineIndex;
        Scale = scale;
    }

    /// <summary>
    /// Gets the font the glyph belongs to: the run's font, or the fallback font (from
    /// <see cref="TextOptions.FallbackFontFamilies"/>) that supplied it. <see cref="GlyphId"/> is an index into this
    /// font; pass both to <see cref="Font.RenderGlyphOutline"/> for the outline.
    /// </summary>
    public Font Font { get; }

    /// <summary>Gets the glyph id (index into <see cref="Font"/>; 0 is .notdef).</summary>
    public ushort GlyphId { get; }

    /// <summary>
    /// Gets the x of the glyph's origin (pen position plus any GPOS placement), in pixels, in the
    /// <see cref="TextOptions.Origin"/> coordinate space.
    /// </summary>
    public float X { get; }

    /// <summary>
    /// Gets the y of the glyph's origin (on the baseline, moved by any GPOS placement), in pixels, y down, in the
    /// <see cref="TextOptions.Origin"/> coordinate space.
    /// </summary>
    public float Y { get; }

    /// <summary>Gets the glyph's horizontal advance in pixels, including GPOS (kerning) adjustments.</summary>
    public float AdvanceX { get; }

    /// <summary>Gets the glyph's vertical advance in pixels, including GPOS adjustments.</summary>
    public float AdvanceY { get; }

    /// <summary>
    /// Gets the y of the baseline of the glyph's line, in pixels (for horizontal layout; <see cref="Y"/> minus the
    /// glyph's vertical GPOS placement). <c>Y - BaselineY</c> is the placement relative to the baseline.
    /// </summary>
    public float BaselineY { get; }

    /// <summary>
    /// Gets the UTF-16 index in the source text of the first character of the glyph's cluster (for a ligature, its
    /// first character).
    /// </summary>
    public int StringIndex { get; }

    /// <summary>Gets the code point the glyph was laid out for.</summary>
    public CodePoint CodePoint { get; }

    /// <summary>
    /// Gets the glyph type: <see cref="GlyphType.Standard"/>, <see cref="GlyphType.Fallback"/> (the font had no
    /// glyph for the character) or <see cref="GlyphType.ColrLayer"/> (one layer of a colour glyph; all layers of one
    /// character share a position).
    /// </summary>
    public GlyphType GlyphType { get; }

    /// <summary>Gets a value indicating whether the glyph is .notdef (glyph id 0), the "missing glyph" box.</summary>
    public bool IsNotDef => GlyphId == 0;

    /// <summary>Gets the number of the line the glyph is on (0 for the first line laid out).</summary>
    public int LineIndex { get; }

    /// <summary>
    /// Gets the pixels per font unit the glyph is drawn at (x, y). It equals
    /// <c>Font.Size * Dpi / (72 * UnitsPerEm)</c> on both axes, except in a <see cref="TextAttributes.Subscript"/> or
    /// <see cref="TextAttributes.Superscript"/> run, where the font's sub/superscript sizes shrink it (non-uniformly).
    /// <see cref="Font.RenderGlyphOutline"/> draws at the font's own size, so scale its output by
    /// <c>Scale / (Font.Size * dpi / (72 * UnitsPerEm))</c> about the origin for such glyphs.
    /// </summary>
    public Vector2 Scale { get; }
}

using System;
using System.Collections.Generic;
using System.Numerics;

namespace CodeBrix.Imaging.Fonts;

/// <summary>
/// Shapes text into positioned glyphs - the same layout <see cref="TextRenderer"/> and <see cref="TextMeasurer"/>
/// use (substitution, kerning and mark positioning, bidi, line breaking, alignment, fallback fonts, variation
/// instances) - for callers that draw glyphs themselves, for example from a glyph atlas.
/// </summary>
public static class TextShaper
{
    /// <summary>
    /// Shapes and lays out the text and returns every glyph with its font, glyph id, position, advance and source
    /// index, in layout order.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The layout options (font, size, DPI, origin, kerning, features, wrapping...).</param>
    /// <returns>The positioned glyphs; empty for empty text. New lines produce no glyphs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    public static IReadOnlyList<ShapedGlyph> ShapeText(string text, TextOptions options)
        => ShapeText((text ?? string.Empty).AsSpan(), options);

    /// <summary>
    /// Shapes and lays out the text and returns every glyph with its font, glyph id, position, advance and source
    /// index, in layout order.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The layout options (font, size, DPI, origin, kerning, features, wrapping...).</param>
    /// <returns>The positioned glyphs; empty for empty text. New lines produce no glyphs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    public static IReadOnlyList<ShapedGlyph> ShapeText(ReadOnlySpan<char> text, TextOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        if (text.IsEmpty) return Array.Empty<ShapedGlyph>();

        var layout = TextLayout.GenerateLayout(text, options);
        var stringIndexes = CodePointToStringIndexes(text);
        var dpi = options.Dpi;
        var result = new ShapedGlyph[layout.Count];
        for (var i = 0; i < layout.Count; i++)
        {
            var glyphLayout = layout[i];
            var glyph = glyphLayout.Glyph;
            var metrics = glyph.GlyphMetrics;

            // The renderer draws a glyph at Location * dpi, moved by its offset (GPOS placement or
            // sub/superscript shift; font units, y down).
            var scale = new Vector2(glyph.PointSize * dpi) / metrics.ScaleFactor;
            var origin = glyphLayout.Location * dpi;
            var offset = metrics.Offset * scale;

            var codePointOffset = glyphLayout.CodePointOffset;
            var stringIndex = codePointOffset >= 0 && codePointOffset < stringIndexes.Length
                ? stringIndexes[codePointOffset]
                : -1;

            result[i] = new ShapedGlyph(
                metrics.SourceFont ?? metrics.TextRun?.Font ?? options.Font,
                metrics.GlyphId,
                origin.X + offset.X,
                origin.Y + offset.Y,
                metrics.AdvanceWidth * scale.X,
                metrics.AdvanceHeight * scale.Y,
                origin.Y,
                stringIndex,
                metrics.CodePoint,
                metrics.GlyphType,
                glyphLayout.LineIndex,
                scale);
        }

        return result;
    }

    /// <summary>The UTF-16 index of each code point of the text, in order.</summary>
    private static int[] CodePointToStringIndexes(ReadOnlySpan<char> text)
    {
        var indexes = new List<int>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            indexes.Add(i);
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
        }

        return indexes.ToArray();
    }
}

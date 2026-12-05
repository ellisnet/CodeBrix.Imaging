// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

namespace CodeBrix.Imaging.Fonts.Tables.TrueType.Glyphs;

//was previously: namespace SixLabors.Fonts.Tables.TrueType.Glyphs;

internal class EmptyGlyphLoader : GlyphLoader
{
    private readonly Bounds fallbackEmptyBounds;
    private GlyphVector? glyph;
    private bool loop;

    public EmptyGlyphLoader(Bounds fallbackEmptyBounds)
    {
        this.fallbackEmptyBounds = fallbackEmptyBounds;
    }

    public override GlyphVector CreateGlyph(GlyphTable table)
    {
        // CodeBrix: an empty glyph has no ink, so it gets a zero box - the same for every empty glyph, whatever was
        // requested before. The upstream logic below (kept for GlyphTable.LegacyEmptyGlyphs, which reproduces the
        // layout of earlier versions) handed the FIRST empty glyph a font resolved the outline of glyph 0 and every
        // later one the font's head box, so line layout depended on the order glyphs were first requested.
        if (!table.LegacyEmptyGlyphs) return GlyphVector.EmptyWithoutInk();

        if (loop)
        {
            if (glyph is null) glyph = GlyphVector.Empty(fallbackEmptyBounds);

            return glyph.Value;
        }

        loop = true;
        return table.GetGlyph(0);
    }
}
// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using CodeBrix.Imaging.Fonts.Tables.Variations;

namespace CodeBrix.Imaging.Fonts.Tables.Cff;

//was previously: namespace SixLabors.Fonts.Tables.Cff;

internal sealed class Cff2Table : Table, ICffTable
{
    internal const string TableName = "CFF2";

    private readonly CffGlyphData[] glyphs;

    // CodeBrix: CFF2 support (the upstream class threw NotSupportedException); see Cff2Parser.
    public Cff2Table(CffGlyphData[] glyphs, ItemVariationStore variationStore)
    {
        this.glyphs = glyphs;
        VariationStore = variationStore;
    }

    public int GlyphCount => glyphs.Length;

    /// <summary>Gets the variation store the charstrings' blend operators refer to (null when the font has none).</summary>
    public ItemVariationStore VariationStore { get; }

    public CffGlyphData GetGlyph(int index)
    {
        return glyphs[index];
    }

    public static Cff2Table Load(FontReader fontReader)
    {
        if (!fontReader.TryGetReaderAtTablePosition(TableName, out var binaryReader, out var header)) return null;

        using (binaryReader)
        {
            return Cff2Parser.Parse(binaryReader.ReadBytes((int)header.Length));
        }
    }

    public static Cff2Table Load(BigEndianBinaryReader reader, int length)
    {
        return Cff2Parser.Parse(reader.ReadBytes(length));
    }
}

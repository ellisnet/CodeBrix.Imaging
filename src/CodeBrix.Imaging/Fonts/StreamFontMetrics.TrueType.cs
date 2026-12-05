// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

//using System;
using System.Numerics;
using CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic;
using CodeBrix.Imaging.Fonts.Tables.General;
using CodeBrix.Imaging.Fonts.Tables.General.Colr;
using CodeBrix.Imaging.Fonts.Tables.General.Kern;
using CodeBrix.Imaging.Fonts.Tables.General.Name;
using CodeBrix.Imaging.Fonts.Tables.General.Post;
using CodeBrix.Imaging.Fonts.Tables.TrueType;
using CodeBrix.Imaging.Fonts.Tables.TrueType.Glyphs;
using CodeBrix.Imaging.Fonts.Tables.TrueType.Hinting;
using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Fonts.Unicode;

namespace CodeBrix.Imaging.Fonts;

//was previously: namespace SixLabors.Fonts;

/// <content>
///     Contains TrueType specific methods.
/// </content>
internal partial class StreamFontMetrics
{
    //Was previously: [ThreadStatic] private TrueTypeInterpreter interpreter;
    private TrueTypeInterpreter interpreter;

    internal void ApplyTrueTypeHinting(HintingMode hintingMode, GlyphMetrics metrics, ref GlyphVector glyphVector,
        Vector2 scaleXY, float scaledPPEM)
    {
        if (hintingMode == HintingMode.None || outlineType != OutlineType.TrueType) return;

        // A variation instance is drawn unhinted: the hinting programs are written for the default outlines and
        // this interpreter does not apply 'cvar' (varied control values).
        if (variationInstance is not null) return;

        var tables = trueTypeFontTables!;
        if (interpreter == null)
        {
            var maxp = tables.Maxp;
            interpreter = new TrueTypeInterpreter(
                maxp.MaxStackElements,
                maxp.MaxStorage,
                maxp.MaxFunctionDefs,
                maxp.MaxInstructionDefs,
                maxp.MaxTwilightPoints);

            var fpgm = tables.Fpgm;
            if (fpgm is not null) interpreter.InitializeFunctionDefs(fpgm.Instructions);
        }

        var cvt = tables.Cvt;
        var prep = tables.Prep;
        var scaleFactor = scaledPPEM / UnitsPerEm;
        interpreter.SetControlValueTable(cvt?.ControlValues, scaleFactor, scaledPPEM, prep?.Instructions);

        var bounds = glyphVector.GetBounds();

        var pp1 = new Vector2(bounds.Min.X - metrics.LeftSideBearing * scaleXY.X, 0);
        var pp2 = new Vector2(pp1.X + metrics.AdvanceWidth * scaleXY.X, 0);
        var pp3 = new Vector2(0, bounds.Max.Y + metrics.TopSideBearing * scaleXY.Y);
        var pp4 = new Vector2(0, pp3.Y - metrics.AdvanceHeight * scaleXY.Y);

        GlyphVector.Hint(hintingMode, ref glyphVector, interpreter, pp1, pp2, pp3, pp4);
    }

    private static StreamFontMetrics LoadTrueTypeFont(FontReader reader)
    {
        // Load using recommended order for best performance.
        // https://www.microsoft.com/typography/otspec/recom.htm#TableOrdering
        // 'head', 'hhea', 'maxp', OS/2, 'hmtx', LTSH, VDMX, 'hdmx', 'cmap', 'fpgm', 'prep', 'cvt ', 'loca', 'glyf', 'kern', 'name', 'post', 'gasp', PCLT, DSIG
        var head = reader.GetTable<HeadTable>();
        var hhea = reader.GetTable<HorizontalHeadTable>();
        var maxp = reader.GetTable<MaximumProfileTable>();
        var os2 = reader.GetTable<OS2Table>();
        var htmx = reader.GetTable<HorizontalMetricsTable>();
        var cmap = reader.GetTable<CMapTable>();
        var fpgm = reader.TryGetTable<FpgmTable>();
        var prep = reader.TryGetTable<PrepTable>();
        var cvt = reader.TryGetTable<CvtTable>();
        var loca = reader.GetTable<IndexLocationTable>();
        var glyf = reader.GetTable<GlyphTable>();
        var kern = reader.TryGetTable<KerningTable>();
        var name = reader.GetTable<NameTable>();
        var post = reader.GetTable<PostTable>();

        var vhea = reader.TryGetTable<VerticalHeadTable>();
        VerticalMetricsTable vmtx = null;
        if (vhea is not null) vmtx = reader.TryGetTable<VerticalMetricsTable>();

        var gdef = reader.TryGetTable<GlyphDefinitionTable>();
        var gSub = reader.TryGetTable<GSubTable>();
        var gPos = reader.TryGetTable<GPosTable>();

        var colr = reader.TryGetTable<ColrTable>();
        var cpal = reader.TryGetTable<CpalTable>();

        TrueTypeFontTables tables = new(cmap, head, hhea, htmx, maxp, name, os2, post, glyf, loca)
        {
            Fpgm = fpgm,
            Prep = prep,
            Cvt = cvt,
            Kern = kern,
            Vhea = vhea,
            Vmtx = vmtx,
            Gdef = gdef,
            GSub = gSub,
            GPos = gPos,
            Colr = colr,
            Cpal = cpal
        };

        return new StreamFontMetrics(tables, FontVariationTables.TryCreate(reader, name));
    }

    //Was previously:
    //private GlyphMetrics CreateTrueTypeGlyphMetrics(
    //    CodePoint codePoint,
    //    ushort glyphId,
    //    GlyphType glyphType,
    //    ushort palleteIndex = 0)

    private TrueTypeGlyphMetrics CreateTrueTypeGlyphMetrics(
        CodePoint codePoint,
        ushort glyphId,
        GlyphType glyphType,
        ushort palleteIndex = 0)
    {
        var tables = trueTypeFontTables!;
        var glyf = tables.Glyf;
        var htmx = tables.Htmx;
        var vtmx = tables.Vmtx;

        GlyphVector vector;
        ushort advanceWidth;
        short lsb;
        ushort advancedHeight;
        short tsb;
        if (variationInstance is not null)
        {
            GetVariedTrueTypeGlyph(glyphId, out vector, out advanceWidth, out lsb, out advancedHeight, out tsb);
        }
        else
        {
            vector = glyf.GetGlyph(glyphId);
            var bounds = vector.GetBounds();
            advanceWidth = htmx.GetAdvancedWidth(glyphId);
            lsb = htmx.GetLeftSideBearing(glyphId);

            // Provide a default for the advance height. This is overwritten for vertical fonts.
            advancedHeight = (ushort)(Ascender - Descender);
            tsb = (short)(Ascender - bounds.Max.Y);
            if (vtmx != null)
            {
                advancedHeight = vtmx.GetAdvancedHeight(glyphId);
                tsb = vtmx.GetTopSideBearing(glyphId);
            }
        }

        GlyphColor? color = null;
        if (glyphType == GlyphType.ColrLayer)
            // 0xFFFF is special index meaning use foreground color and thus leave unset
            if (palleteIndex != 0xFFFF)
            {
                var cpal = tables.Cpal;
                color = cpal?.GetGlyphColor(0, palleteIndex);
            }

        return new TrueTypeGlyphMetrics(
            this,
            codePoint,
            vector,
            advanceWidth,
            advancedHeight,
            lsb,
            tsb,
            UnitsPerEm,
            glyphId,
            glyphType,
            color);
    }

    /// <summary>
    /// Creates a TrueType glyph metrics with a specific color (for COLRv1).
    /// </summary>
    private TrueTypeGlyphMetrics CreateTrueTypeGlyphMetricsWithColor(
        CodePoint codePoint,
        ushort glyphId,
        GlyphType glyphType,
        GlyphColor color)
    {
        var tables = trueTypeFontTables!;
        var glyf = tables.Glyf;
        var htmx = tables.Htmx;
        var vtmx = tables.Vmtx;

        GlyphVector vector;
        ushort advanceWidth;
        short lsb;
        ushort advancedHeight;
        short tsb;
        if (variationInstance is not null)
        {
            GetVariedTrueTypeGlyph(glyphId, out vector, out advanceWidth, out lsb, out advancedHeight, out tsb);
        }
        else
        {
            vector = glyf.GetGlyph(glyphId);
            var bounds = vector.GetBounds();
            advanceWidth = htmx.GetAdvancedWidth(glyphId);
            lsb = htmx.GetLeftSideBearing(glyphId);

            // Provide a default for the advance height. This is overwritten for vertical fonts.
            advancedHeight = (ushort)(Ascender - Descender);
            tsb = (short)(Ascender - bounds.Max.Y);
            if (vtmx != null)
            {
                advancedHeight = vtmx.GetAdvancedHeight(glyphId);
                tsb = vtmx.GetTopSideBearing(glyphId);
            }
        }

        return new TrueTypeGlyphMetrics(
            this,
            codePoint,
            vector,
            advanceWidth,
            advancedHeight,
            lsb,
            tsb,
            UnitsPerEm,
            glyphId,
            glyphType,
            color);
    }
}
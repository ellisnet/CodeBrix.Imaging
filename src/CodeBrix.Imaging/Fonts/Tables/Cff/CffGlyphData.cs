// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System.Numerics;
using CodeBrix.Imaging.Fonts.Tables.Variations;

#pragma warning disable IDE0251
namespace CodeBrix.Imaging.Fonts.Tables.Cff;

//was previously: namespace SixLabors.Fonts.Tables.Cff;

internal struct CffGlyphData
{
    private readonly byte[][] globalSubrBuffers;
    private readonly byte[][] localSubrBuffers;
    private readonly byte[] charStrings;
    private readonly int nominalWidthX;

    // CFF2 only: the variation store, the glyph's default vsindex, and the blend scalars of an instance
    // ([vsindex][region]; null means the default instance, where every blend yields its default values).
    private readonly ItemVariationStore variationStore;
    private readonly int defaultVsIndex;
    private readonly float[][] blendScalars;

    public CffGlyphData(
        ushort glyphIndex,
        byte[][] globalSubrBuffers,
        byte[][] localSubrBuffers,
        int nominalWidthX,
        byte[] charStrings)
    {
        GlyphIndex = glyphIndex;
        this.globalSubrBuffers = globalSubrBuffers;
        this.localSubrBuffers = localSubrBuffers;
        this.nominalWidthX = nominalWidthX;
        this.charStrings = charStrings;
        variationStore = null;
        defaultVsIndex = 0;
        blendScalars = null;

        GlyphName = null;
    }

    public CffGlyphData(
        ushort glyphIndex,
        byte[][] globalSubrBuffers,
        byte[][] localSubrBuffers,
        byte[] charStrings,
        ItemVariationStore variationStore,
        int defaultVsIndex,
        float[][] blendScalars)
    {
        GlyphIndex = glyphIndex;
        this.globalSubrBuffers = globalSubrBuffers;
        this.localSubrBuffers = localSubrBuffers;
        nominalWidthX = 0;
        this.charStrings = charStrings;
        this.variationStore = variationStore;
        this.defaultVsIndex = defaultVsIndex;
        this.blendScalars = blendScalars;

        GlyphName = null;
    }

    /// <summary>Returns a copy of a CFF2 glyph whose blends use the given instance scalars.</summary>
    public readonly CffGlyphData WithBlendScalars(float[][] scalars)
        => new(GlyphIndex, globalSubrBuffers, localSubrBuffers, charStrings, variationStore, defaultVsIndex, scalars)
        {
            GlyphName = GlyphName
        };

    public readonly ushort GlyphIndex { get; }

    public string GlyphName { get; set; }

    public Bounds GetBounds()
    {
        using var engine = new CffEvaluationEngine(
            charStrings,
            globalSubrBuffers,
            localSubrBuffers,
            nominalWidthX,
            variationStore,
            defaultVsIndex,
            blendScalars);

        return engine.GetBounds();
    }

    public void RenderTo(IGlyphRenderer renderer, Vector2 scale, Vector2 offset)
    {
        using var engine = new CffEvaluationEngine(
            charStrings,
            globalSubrBuffers,
            localSubrBuffers,
            nominalWidthX,
            variationStore,
            defaultVsIndex,
            blendScalars);

        engine.RenderTo(renderer, scale, offset);
    }
}
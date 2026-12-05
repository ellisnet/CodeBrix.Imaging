using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.Imaging.Fonts.Tables.Cff;
using CodeBrix.Imaging.Fonts.Tables.TrueType.Glyphs;
using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Fonts.Unicode;

namespace CodeBrix.Imaging.Fonts;

/// <summary>
/// Variable-font support. A font loaded from a stream is always its default instance and never applies any
/// variation data. An instance (<see cref="CreateVariationInstance"/>) is a separate <see cref="StreamFontMetrics"/>
/// that shares the parsed tables of its base font and has its own glyph caches; all variation arithmetic happens
/// in the instance.
/// </summary>
internal partial class StreamFontMetrics
{
    private const int MaxCompositeDepth = 32;

    private readonly FontVariationTables variationTables;
    private readonly VariationInstance variationInstance;
    private readonly Dictionary<string, StreamFontMetrics> instanceCache = new();

    // Which source Initialize chose for ascender/descender/line gap, so MVAR deltas go to the same values.
    private int ascenderSource;
    private short xHeight;
    private short capHeight;

    private StreamFontMetrics(StreamFontMetrics source, VariationInstance instance)
    {
        trueTypeFontTables = source.trueTypeFontTables;
        compactFontTables = source.compactFontTables;
        outlineType = source.outlineType;
        description = source.description;
        variationTables = source.variationTables;
        variationInstance = instance;

        var glyphCount = source.glyphCache.Length;
        glyphCache = new GlyphMetrics[glyphCount][];
        if (source.colorGlyphCache is not null) colorGlyphCache = new GlyphMetrics[glyphCount][];

        if (outlineType == OutlineType.TrueType)
            Initialize(trueTypeFontTables);
        else
            Initialize(compactFontTables);

        ApplyMetricVariations();
    }

    /// <summary>Gets the instance state, or null for a font at its default instance.</summary>
    internal VariationInstance VariationInstance => variationInstance;

    /// <summary>
    /// Gets a value indicating whether empty glyphs follow the order-dependent rule of earlier versions
    /// (<see cref="FontCollection.UseLegacyEmptyGlyphLayout"/>); always false for a CFF font, which never had it.
    /// </summary>
    internal bool UsesLegacyEmptyGlyphLayout => trueTypeFontTables?.Glyf.LegacyEmptyGlyphs ?? false;

    /// <summary>
    /// Switches empty glyphs of this font to the order-dependent rule of earlier versions. Call it right after
    /// loading, before any glyph is read. Variation instances always use the fixed rule.
    /// </summary>
    internal void EnableLegacyEmptyGlyphLayout()
    {
        if (trueTypeFontTables is not null) trueTypeFontTables.Glyf.LegacyEmptyGlyphs = true;
    }

    /// <summary>Gets the variation tables of a variable font, or null.</summary>
    internal FontVariationTables VariationTables => variationTables;

    /// <summary>Gets a value indicating whether the font has an 'fvar' table.</summary>
    internal bool IsVariableFont => variationTables is not null;

    /// <inheritdoc />
    public override IReadOnlyList<FontVariationAxis> VariationAxes
        => variationTables is null ? Array.Empty<FontVariationAxis>() : variationTables.FVar.Axes;

    /// <inheritdoc />
    public override IReadOnlyList<FontNamedInstance> NamedInstances
        => variationTables is null ? Array.Empty<FontNamedInstance>() : variationTables.FVar.NamedInstances;

    /// <inheritdoc />
    public override IReadOnlyList<FontVariation> Variations
        => variationInstance is null ? Array.Empty<FontVariation>() : variationInstance.Settings;

    /// <inheritdoc />
    public override short XHeight => xHeight;

    /// <inheritdoc />
    public override short CapHeight => capHeight;

    /// <inheritdoc />
    internal override FontMetrics CreateVariationInstance(IEnumerable<FontVariation> variations)
    {
        if (variationTables is null || variations is null) return this;

        var baseFont = variationInstance is null ? this : null;
        if (baseFont is null)
            throw new InvalidOperationException("A variation instance is created from the default instance only.");

        var coordinates = variationTables.Normalize(variations, out var applied);
        var isDefault = true;
        foreach (var c in coordinates)
            if (c != 0)
            {
                isDefault = false;
                break;
            }

        // A request that lands on the default instance IS the default font: same object, same caches, same output.
        return isDefault ? this : GetOrCreateInstance(coordinates, applied);
    }

    /// <summary>
    /// Creates an instance from normalized coordinates even when they are all zero. Used by tests to check that
    /// the variation code paths reproduce the default instance exactly.
    /// </summary>
    internal StreamFontMetrics CreateInstanceFromNormalized(float[] coordinates)
    {
        if (variationTables is null) throw new InvalidOperationException("The font has no variation axes.");

        return new StreamFontMetrics(this, new VariationInstance(variationTables, coordinates, Array.Empty<FontVariation>()));
    }

    /// <inheritdoc />
    internal override float GetVariationDelta(uint variationIndex)
        => variationInstance is null || variationIndex == ItemVariationStore.NoVariationIndex
            ? 0F
            : variationInstance.GetGdefDelta(variationIndex);

    /// <inheritdoc />
    internal override bool TryCreateGlyphMetrics(ushort glyphId, out GlyphMetrics metrics)
    {
        if (glyphId >= glyphCache.Length)
        {
            metrics = null;
            return false;
        }

        // U+FFFD stands in for the missing source character: it is neither white space nor default-ignorable, so
        // the outline is always drawn.
        metrics = CreateGlyphMetrics(
            new CodePoint(0xFFFD),
            glyphId,
            glyphId == 0 ? GlyphType.Fallback : GlyphType.Standard);
        return true;
    }

    private StreamFontMetrics GetOrCreateInstance(float[] coordinates, FontVariation[] applied)
    {
        var key = VariationInstance.CreateKey(coordinates);
        lock (instanceCache)
        {
            if (instanceCache.TryGetValue(key, out var existing)) return existing;

            var created = new StreamFontMetrics(this, new VariationInstance(variationTables, coordinates, applied));
            instanceCache[key] = created;
            return created;
        }
    }

    private void ApplyMetricVariations()
    {
        var v = variationInstance;
        if (v is null) return;

        if (ascenderSource == 2)
        {
            // usWinAscent / usWinDescent ('hcla' / 'hcld'); the descender is the negated usWinDescent.
            ascender = RoundToShort(ascender + v.GetMetricDelta("hcla"));
            descender = RoundToShort(descender - v.GetMetricDelta("hcld"));
            lineHeight = (short)(ascender - descender);
        }
        else
        {
            // Typographic or hhea metrics both take the 'hasc' / 'hdsc' / 'hlgp' deltas.
            ascender = RoundToShort(ascender + v.GetMetricDelta("hasc"));
            descender = RoundToShort(descender + v.GetMetricDelta("hdsc"));
            lineGap = RoundToShort(lineGap + v.GetMetricDelta("hlgp"));
            lineHeight = (short)(ascender - descender + lineGap);
        }

        subscriptXSize = RoundToShort(subscriptXSize + v.GetMetricDelta("sbxs"));
        subscriptYSize = RoundToShort(subscriptYSize + v.GetMetricDelta("sbys"));
        subscriptXOffset = RoundToShort(subscriptXOffset + v.GetMetricDelta("sbxo"));
        subscriptYOffset = RoundToShort(subscriptYOffset + v.GetMetricDelta("sbyo"));
        superscriptXSize = RoundToShort(superscriptXSize + v.GetMetricDelta("spxs"));
        superscriptYSize = RoundToShort(superscriptYSize + v.GetMetricDelta("spys"));
        superscriptXOffset = RoundToShort(superscriptXOffset + v.GetMetricDelta("spxo"));
        superscriptYOffset = RoundToShort(superscriptYOffset + v.GetMetricDelta("spyo"));
        strikeoutSize = RoundToShort(strikeoutSize + v.GetMetricDelta("strs"));
        strikeoutPosition = RoundToShort(strikeoutPosition + v.GetMetricDelta("stro"));
        underlineThickness = RoundToShort(underlineThickness + v.GetMetricDelta("unds"));
        underlinePosition = RoundToShort(underlinePosition + v.GetMetricDelta("undo"));
        xHeight = RoundToShort(xHeight + v.GetMetricDelta("xhgt"));
        capHeight = RoundToShort(capHeight + v.GetMetricDelta("cpht"));
    }

    private static short RoundToShort(float value)
        => (short)Math.Clamp(MathF.Round(value), short.MinValue, short.MaxValue);

    private static ushort RoundToUShort(float value)
        => (ushort)Math.Clamp(MathF.Round(value), 0, ushort.MaxValue);

    /// <summary>
    /// Builds the varied outline and metrics of a TrueType glyph: gvar deltas on the points (with IUP), composite
    /// component offsets, phantom points, then HVAR (or the phantom points) for the advance.
    /// </summary>
    private void GetVariedTrueTypeGlyph(
        ushort glyphId,
        out GlyphVector vector,
        out ushort advanceWidth,
        out short leftSideBearing,
        out ushort advanceHeight,
        out short topSideBearing)
    {
        var tables = trueTypeFontTables;
        var htmx = tables.Htmx;
        var vtmx = tables.Vmtx;
        var v = variationInstance;

        var defaultAdvance = htmx.GetAdvancedWidth(glyphId);
        var defaultLsb = htmx.GetLeftSideBearing(glyphId);

        vector = BuildVariedGlyph(glyphId, 0, out var defaultBounds, out var phantom);
        var defaultPhantom = CreatePhantomPoints(glyphId, defaultBounds);

        // Keep the left phantom point (the glyph origin) where the default instance has it.
        var shift = phantom[0].X - defaultPhantom[0].X;
        if (shift != 0) vector = GlyphVector.Translate(vector, -shift, 0);

        var bounds = vector.GetBounds();

        advanceWidth = v.HasHorizontalMetricsVariations
            ? RoundToUShort(defaultAdvance + v.GetAdvanceWidthDelta(glyphId))
            : RoundToUShort(phantom[1].X - phantom[0].X);
        leftSideBearing = vector.HasValue()
            ? RoundToShort(defaultLsb + (bounds.Min.X - defaultBounds.Min.X))
            : defaultLsb;

        if (vtmx is not null)
        {
            var defaultAdvanceHeight = vtmx.GetAdvancedHeight(glyphId);
            advanceHeight = v.HasVerticalMetricsVariations
                ? RoundToUShort(defaultAdvanceHeight + v.GetAdvanceHeightDelta(glyphId))
                : RoundToUShort(phantom[2].Y - phantom[3].Y);
            topSideBearing = vector.HasValue()
                ? RoundToShort(vtmx.GetTopSideBearing(glyphId) + (defaultBounds.Max.Y - bounds.Max.Y) + (phantom[2].Y - defaultPhantom[2].Y))
                : vtmx.GetTopSideBearing(glyphId);
        }
        else
        {
            advanceHeight = (ushort)(Ascender - Descender);
            topSideBearing = (short)(Ascender - bounds.Max.Y);
        }
    }

    /// <summary>
    /// The four phantom points of the default instance: left/right origin from the bounding box, left side
    /// bearing and advance; top/bottom from the top side bearing and advance height.
    /// </summary>
    private Vector2[] CreatePhantomPoints(ushort glyphId, Bounds bounds)
    {
        var tables = trueTypeFontTables;
        var advance = tables.Htmx.GetAdvancedWidth(glyphId);
        var lsb = tables.Htmx.GetLeftSideBearing(glyphId);
        float advanceHeight;
        float tsb;
        if (tables.Vmtx is not null)
        {
            advanceHeight = tables.Vmtx.GetAdvancedHeight(glyphId);
            tsb = tables.Vmtx.GetTopSideBearing(glyphId);
        }
        else
        {
            // No vertical metrics: the vertical phantom points only carry deltas here, their position is not used.
            advanceHeight = Ascender - Descender;
            tsb = Ascender - bounds.Max.Y;
        }

        var pp1 = new Vector2(bounds.Min.X - lsb, 0);
        var pp2 = new Vector2(pp1.X + advance, 0);
        var pp3 = new Vector2(0, bounds.Max.Y + tsb);
        var pp4 = new Vector2(0, pp3.Y - advanceHeight);
        return new[] { pp1, pp2, pp3, pp4 };
    }

    private GlyphVector BuildVariedGlyph(ushort glyphId, int depth, out Bounds defaultBounds, out Vector2[] phantom)
    {
        var tables = trueTypeFontTables;
        var glyf = tables.Glyf;
        var v = variationInstance;

        if (glyphId >= glyf.GlyphCount || depth > MaxCompositeDepth)
        {
            defaultBounds = default;
            phantom = CreatePhantomPoints(0, default);
            return GlyphVector.EmptyWithoutInk();
        }

        var loader = glyf.GetLoader(glyphId);
        switch (loader)
        {
            case SimpleGlyphLoader simple when simple.Xs.Length > 0:
            {
                var count = simple.Xs.Length;
                defaultBounds = simple.Bounds;
                var points = new Vector2[count + 4];
                for (var i = 0; i < count; i++) points[i] = new Vector2(simple.Xs[i], simple.Ys[i]);

                CreatePhantomPoints(glyphId, defaultBounds).CopyTo(points, count);
                ApplyDeltas(v.GetGlyphDeltas(glyphId, points, simple.EndPoints), points);

                phantom = points.AsSpan(count, 4).ToArray();
                var outline = points.AsSpan(0, count).ToArray();
                return new GlyphVector(outline, simple.OnCurves, simple.EndPoints, CalculateBounds(outline),
                    simple.Instructions);
            }

            case CompositeGlyphLoader composite:
            {
                var components = composite.Components;
                defaultBounds = composite.Bounds;
                var points = new Vector2[components.Length + 4];
                for (var i = 0; i < components.Length; i++) points[i] = components[i].Transformation.Translation;

                CreatePhantomPoints(glyphId, defaultBounds).CopyTo(points, components.Length);
                var deltas = v.GetGlyphDeltas(glyphId, points, ReadOnlySpan<ushort>.Empty);
                ApplyDeltas(deltas, points);

                GlyphVector glyph = default;
                var hasBounds = false;
                var min = new Vector2(float.MaxValue);
                var max = new Vector2(float.MinValue);
                for (var i = 0; i < components.Length; i++)
                {
                    var component = components[i];
                    var child = BuildVariedGlyph(component.GlyphIndex, depth + 1, out _, out _);
                    if (!child.HasValue()) continue;

                    // The component offset is a point of the composite: it takes the composite's deltas when the
                    // arguments are x/y offsets (point-matched components keep their offset, as the default does).
                    var transform = component.Transformation;
                    if ((component.Flags & CompositeGlyphFlags.ArgsAreXYValues) != 0) transform.Translation = points[i];

                    var placed = GlyphVector.Transform(GlyphVector.DeepClone(child), transform);
                    var placedBounds = placed.GetBounds();
                    min = Vector2.Min(min, placedBounds.Min);
                    max = Vector2.Max(max, placedBounds.Max);
                    hasBounds = true;
                    glyph = GlyphVector.Append(glyph, placed, default);
                }

                phantom = points.AsSpan(components.Length, 4).ToArray();
                if (!glyph.HasValue()) return GlyphVector.EmptyWithoutInk();

                return hasBounds ? GlyphVector.WithCompositeBounds(glyph, new Bounds(min, max)) : glyph;
            }

            case TransformedGlyphLoader transformed when transformed.GlyphVector.EntryCount == 1
                                                         && transformed.GlyphVector.HasValue():
            {
                // A WOFF2 simple glyph: vary its single contour set like a glyf simple glyph.
                var entry = transformed.GlyphVector.GetEntry(0);
                var count = entry.ControlPoints.Length;
                defaultBounds = transformed.GlyphVector.GetBounds();
                var points = new Vector2[count + 4];
                entry.ControlPoints.AsSpan().CopyTo(points);
                CreatePhantomPoints(glyphId, defaultBounds).CopyTo(points, count);
                ApplyDeltas(v.GetGlyphDeltas(glyphId, points, entry.EndPoints), points);

                phantom = points.AsSpan(count, 4).ToArray();
                var outline = points.AsSpan(0, count).ToArray();
                return new GlyphVector(outline, entry.OnCurves, entry.EndPoints, CalculateBounds(outline),
                    entry.Instructions);
            }

            case TransformedGlyphLoader transformed:
            {
                // A WOFF2 composite glyph arrives already flattened: its outline stays at the default instance
                // (only the advance varies, through HVAR).
                var glyph = GlyphVector.DeepClone(transformed.GlyphVector);
                defaultBounds = glyph.GetBounds();
                phantom = CreatePhantomPoints(glyphId, defaultBounds);
                return glyph;
            }

            default:
            {
                // Empty glyph (no contours): only the phantom points vary.
                defaultBounds = default;
                var points = CreatePhantomPoints(glyphId, default);
                ApplyDeltas(v.GetGlyphDeltas(glyphId, points, ReadOnlySpan<ushort>.Empty), points);
                phantom = points;
                return GlyphVector.EmptyWithoutInk();
            }
        }
    }

    private static void ApplyDeltas(Vector2[] deltas, Vector2[] points)
    {
        if (deltas is null) return;

        for (var i = 0; i < points.Length && i < deltas.Length; i++) points[i] += deltas[i];
    }

    private static Bounds CalculateBounds(Vector2[] points)
    {
        if (points.Length == 0) return default;

        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        foreach (var p in points)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }

        // Rounded like the glyf header bounding box the default instance uses.
        return new Bounds(MathF.Round(min.X), MathF.Round(min.Y), MathF.Round(max.X), MathF.Round(max.Y));
    }

    /// <summary>
    /// The varied CFF2 glyph: the charstring evaluated with the instance's blend scalars, the advance from
    /// hmtx + HVAR, and side bearings moved by how far the outline's box moved.
    /// </summary>
    private void GetVariedCffGlyph(
        ushort glyphId,
        out CffGlyphData glyphData,
        out Bounds bounds,
        out ushort advanceWidth,
        out short leftSideBearing,
        out ushort advanceHeight,
        out short topSideBearing)
    {
        var tables = compactFontTables;
        var v = variationInstance;
        var defaultData = tables.Cff.GetGlyph(glyphId);
        var defaultBounds = defaultData.GetBounds();

        glyphData = defaultData;
        if (tables.Cff is Cff2Table cff2 && cff2.VariationStore is not null)
            glyphData = defaultData.WithBlendScalars(v.GetSubtableScalars(cff2.VariationStore));

        bounds = glyphData.GetBounds();
        var hasOutline = bounds != default;

        advanceWidth = RoundToUShort(tables.Htmx.GetAdvancedWidth(glyphId) + v.GetAdvanceWidthDelta(glyphId));
        leftSideBearing = hasOutline
            ? RoundToShort(tables.Htmx.GetLeftSideBearing(glyphId) + (bounds.Min.X - defaultBounds.Min.X))
            : tables.Htmx.GetLeftSideBearing(glyphId);

        if (tables.Vmtx is not null)
        {
            advanceHeight = RoundToUShort(tables.Vmtx.GetAdvancedHeight(glyphId) + v.GetAdvanceHeightDelta(glyphId));
            topSideBearing = hasOutline
                ? RoundToShort(tables.Vmtx.GetTopSideBearing(glyphId) + (defaultBounds.Max.Y - bounds.Max.Y))
                : tables.Vmtx.GetTopSideBearing(glyphId);
        }
        else
        {
            advanceHeight = (ushort)(Ascender - Descender);
            topSideBearing = (short)(Ascender - bounds.Max.Y);
        }
    }
}

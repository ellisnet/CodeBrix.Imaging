using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// One instance of a variable font: its normalized coordinates and the region scalars of every variation store,
/// computed once and reused for every glyph, metric and positioning delta of the instance.
/// </summary>
internal sealed class VariationInstance
{
    private readonly Lazy<float[]> gdefScalars;
    private readonly Lazy<float[]> hvarScalars;
    private readonly Lazy<float[]> vvarScalars;
    private readonly Lazy<float[]> mvarScalars;
    private readonly Dictionary<ItemVariationStore, float[][]> subtableScalars = new();

    public VariationInstance(FontVariationTables tables, float[] coordinates, IReadOnlyList<FontVariation> settings)
    {
        Tables = tables;
        Coordinates = coordinates;
        Settings = settings;
        gdefScalars = new Lazy<float[]>(() => tables.GdefStore?.ComputeRegionScalars(coordinates));
        hvarScalars = new Lazy<float[]>(() => tables.HVar?.Store.ComputeRegionScalars(coordinates));
        vvarScalars = new Lazy<float[]>(() => tables.VVar?.Store.ComputeRegionScalars(coordinates));
        mvarScalars = new Lazy<float[]>(() => tables.MVar?.Store?.ComputeRegionScalars(coordinates));
    }

    public FontVariationTables Tables { get; }

    /// <summary>Gets one normalized coordinate per fvar axis.</summary>
    public float[] Coordinates { get; }

    /// <summary>Gets the user-space axis values the instance was made from (clamped, known axes only).</summary>
    public IReadOnlyList<FontVariation> Settings { get; }

    public bool HasHorizontalMetricsVariations => Tables.HVar is not null;

    public bool HasVerticalMetricsVariations => Tables.VVar is not null;

    /// <summary>A stable key for caching instances by their normalized coordinates.</summary>
    public static string CreateKey(float[] coordinates)
    {
        var builder = new StringBuilder();
        foreach (var c in coordinates)
            builder.Append(((int)MathF.Round(c * VariationData.F2Dot14Scale)).ToString(CultureInfo.InvariantCulture)).Append(',');

        return builder.ToString();
    }

    /// <summary>The delta of a GDEF/GPOS VariationIndex (packed outer &lt;&lt; 16 | inner).</summary>
    public float GetGdefDelta(uint variationIndex)
    {
        var store = Tables.GdefStore;
        return store is null ? 0F : store.GetDelta(variationIndex, gdefScalars.Value);
    }

    /// <summary>The HVAR advance width delta of a glyph.</summary>
    public float GetAdvanceWidthDelta(int glyphId)
        => Tables.HVar?.GetAdvanceDelta(glyphId, hvarScalars.Value) ?? 0F;

    /// <summary>The VVAR advance height delta of a glyph.</summary>
    public float GetAdvanceHeightDelta(int glyphId)
        => Tables.VVar?.GetAdvanceDelta(glyphId, vvarScalars.Value) ?? 0F;

    /// <summary>The MVAR delta of a font-wide metric, by value tag.</summary>
    public float GetMetricDelta(string tag)
        => Tables.MVar?.GetDelta(tag, mvarScalars.Value) ?? 0F;

    /// <summary>The summed gvar deltas of a glyph's points (null when it does not vary).</summary>
    public Vector2[] GetGlyphDeltas(int glyphId, ReadOnlySpan<Vector2> original,
        ReadOnlySpan<ushort> endPoints)
        => Tables.GVar?.GetDeltas(glyphId, Coordinates, original, endPoints);

    /// <summary>
    /// The scalars of each data subtable's own regions in an ItemVariationStore (indexed [vsindex][region]), as a
    /// CFF2 blend needs them.
    /// </summary>
    public float[][] GetSubtableScalars(ItemVariationStore store)
    {
        lock (subtableScalars)
        {
            if (subtableScalars.TryGetValue(store, out var cached)) return cached;

            var regionScalars = store.ComputeRegionScalars(Coordinates);
            var result = new float[store.DataCount][];
            for (var i = 0; i < result.Length; i++) result[i] = store.GetSubtableScalars(i, regionScalars);

            subtableScalars[store] = result;
            return result;
        }
    }
}

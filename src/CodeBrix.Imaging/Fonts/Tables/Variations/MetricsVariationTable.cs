namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The 'HVAR' (horizontal metrics variations) or 'VVAR' (vertical metrics variations) table. Only the advance
/// deltas are read: side bearings of varied glyphs come from their varied outlines.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/hvar
/// https://learn.microsoft.com/en-us/typography/opentype/spec/vvar
/// </summary>
internal sealed class MetricsVariationTable
{
    internal const string HorizontalTableName = "HVAR";
    internal const string VerticalTableName = "VVAR";

    private readonly DeltaSetIndexMap advanceMap;

    private MetricsVariationTable(ItemVariationStore store, DeltaSetIndexMap advanceMap)
    {
        Store = store;
        this.advanceMap = advanceMap;
    }

    public ItemVariationStore Store { get; }

    public static MetricsVariationTable Load(byte[] data)
    {
        // uint16 majorVersion, uint16 minorVersion, Offset32 itemVariationStoreOffset,
        // Offset32 advanceWidthMappingOffset (or advanceHeightMappingOffset), ...
        var majorVersion = VariationData.ReadUInt16(data, 0);
        if (majorVersion != 1) throw new InvalidFontFileException($"Unsupported HVAR/VVAR version {majorVersion}.");

        var storeOffset = (int)VariationData.ReadUInt32(data, 4);
        var advanceMapOffset = (int)VariationData.ReadUInt32(data, 8);
        var store = ItemVariationStore.Load(data, storeOffset);
        var map = advanceMapOffset == 0 ? null : DeltaSetIndexMap.Load(data, advanceMapOffset);
        return new MetricsVariationTable(store, map);
    }

    /// <summary>The advance delta of a glyph; with no mapping the glyph id is the inner index of subtable 0.</summary>
    public float GetAdvanceDelta(int glyphId, float[] regionScalars)
    {
        var index = advanceMap is null ? (uint)glyphId : advanceMap.Map(glyphId);
        return Store.GetDelta(index, regionScalars);
    }
}

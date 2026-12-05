using System.Collections.Generic;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The 'MVAR' (metrics variations) table: deltas for font-wide metrics, keyed by four-character value tags
/// such as 'hasc' (ascender), 'xhgt' (x-height) or 'stro' (strikeout offset).
/// https://learn.microsoft.com/en-us/typography/opentype/spec/mvar
/// </summary>
internal sealed class MVarTable
{
    internal const string TableName = "MVAR";

    private readonly Dictionary<string, uint> records;

    private MVarTable(ItemVariationStore store, Dictionary<string, uint> records)
    {
        Store = store;
        this.records = records;
    }

    public ItemVariationStore Store { get; }

    public static MVarTable Load(byte[] data)
    {
        // uint16 majorVersion, uint16 minorVersion, uint16 reserved, uint16 valueRecordSize,
        // uint16 valueRecordCount, Offset16 itemVariationStoreOffset, ValueRecord valueRecords[]
        var majorVersion = VariationData.ReadUInt16(data, 0);
        if (majorVersion != 1) throw new InvalidFontFileException($"Unsupported MVAR version {majorVersion}.");

        int recordSize = VariationData.ReadUInt16(data, 6);
        int recordCount = VariationData.ReadUInt16(data, 8);
        int storeOffset = VariationData.ReadUInt16(data, 10);
        var records = new Dictionary<string, uint>(recordCount);
        if (recordSize >= 8)
        {
            for (var i = 0; i < recordCount; i++)
            {
                // Tag valueTag, uint16 deltaSetOuterIndex, uint16 deltaSetInnerIndex
                var at = 12 + i * recordSize;
                var tag = VariationData.ReadTag(data, at);
                uint outer = VariationData.ReadUInt16(data, at + 4);
                uint inner = VariationData.ReadUInt16(data, at + 6);
                records[tag] = (outer << 16) | inner;
            }
        }

        var store = storeOffset == 0 ? null : ItemVariationStore.Load(data, storeOffset);
        return new MVarTable(store, records);
    }

    /// <summary>The delta for one value tag, or zero when the font does not vary that metric.</summary>
    public float GetDelta(string tag, float[] regionScalars)
    {
        if (Store is null || !records.TryGetValue(tag, out var index)) return 0F;

        return Store.GetDelta(index, regionScalars);
    }
}

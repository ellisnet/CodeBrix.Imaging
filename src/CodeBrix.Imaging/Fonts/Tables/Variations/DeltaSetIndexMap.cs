namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// A DeltaSetIndexMap: maps an item (a glyph id, for HVAR/VVAR) to a packed (outer &lt;&lt; 16 | inner)
/// ItemVariationStore index. An item past the end of the map uses the last entry.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/otvarcommonformats#associating-target-items-to-variation-data
/// </summary>
internal sealed class DeltaSetIndexMap
{
    private readonly uint[] entries;

    private DeltaSetIndexMap(uint[] entries)
    {
        this.entries = entries;
    }

    public static DeltaSetIndexMap Load(byte[] data, int offset)
    {
        // uint8 format, uint8 entryFormat, uint16|uint32 mapCount, uint8 mapData[]
        var format = VariationData.ReadUInt8(data, offset);
        var entryFormat = VariationData.ReadUInt8(data, offset + 1);
        int mapCount;
        int at;
        if (format == 0)
        {
            mapCount = VariationData.ReadUInt16(data, offset + 2);
            at = offset + 4;
        }
        else if (format == 1)
        {
            mapCount = (int)VariationData.ReadUInt32(data, offset + 2);
            at = offset + 6;
        }
        else
        {
            throw new InvalidFontFileException($"Unsupported DeltaSetIndexMap format {format}.");
        }

        var innerBits = (entryFormat & 0x0F) + 1;
        var entrySize = ((entryFormat & 0x30) >> 4) + 1;
        VariationData.Check(data, at, mapCount * entrySize);

        var entries = new uint[mapCount];
        for (var i = 0; i < mapCount; i++)
        {
            uint raw = 0;
            for (var b = 0; b < entrySize; b++) raw = (raw << 8) | data[at++];

            var outer = raw >> innerBits;
            var inner = raw & ((1u << innerBits) - 1);
            entries[i] = (outer << 16) | inner;
        }

        return new DeltaSetIndexMap(entries);
    }

    /// <summary>The packed variation index of an item.</summary>
    public uint Map(int item)
    {
        if (entries.Length == 0) return ItemVariationStore.NoVariationIndex;

        return item < entries.Length ? entries[item] : entries[entries.Length - 1];
    }
}

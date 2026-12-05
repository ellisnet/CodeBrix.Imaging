using System;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// An ItemVariationStore (shared by GDEF, HVAR, VVAR, MVAR and CFF2): a list of variation regions plus delta
/// sets addressed by an (outer, inner) index pair.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/otvarcommonformats#item-variation-store
/// </summary>
internal sealed class ItemVariationStore
{
    /// <summary>The outer/inner value meaning "no variation" (a VariationIndex table of 0xFFFF/0xFFFF).</summary>
    public const uint NoVariationIndex = 0xFFFFFFFF;

    // Region list: [region][axis] start/peak/end.
    private readonly float[][] regionStarts;
    private readonly float[][] regionPeaks;
    private readonly float[][] regionEnds;
    private readonly ItemVariationData[] data;

    private ItemVariationStore(float[][] starts, float[][] peaks, float[][] ends, ItemVariationData[] data)
    {
        regionStarts = starts;
        regionPeaks = peaks;
        regionEnds = ends;
        this.data = data;
    }

    public int RegionCount => regionPeaks.Length;

    public int DataCount => data.Length;

    public static ItemVariationStore Load(byte[] bytes, int offset)
    {
        // uint16 format, Offset32 variationRegionListOffset, uint16 itemVariationDataCount,
        // Offset32 itemVariationDataOffsets[itemVariationDataCount]
        var format = VariationData.ReadUInt16(bytes, offset);
        if (format != 1) throw new InvalidFontFileException($"Unsupported ItemVariationStore format {format}.");

        var regionListOffset = (int)VariationData.ReadUInt32(bytes, offset + 2);
        int dataCount = VariationData.ReadUInt16(bytes, offset + 6);

        // VariationRegionList: uint16 axisCount, uint16 regionCount, VariationRegion[regionCount]
        var rl = offset + regionListOffset;
        int axisCount = VariationData.ReadUInt16(bytes, rl);
        int regionCount = VariationData.ReadUInt16(bytes, rl + 2);
        var starts = new float[regionCount][];
        var peaks = new float[regionCount][];
        var ends = new float[regionCount][];
        var at = rl + 4;
        for (var r = 0; r < regionCount; r++)
        {
            starts[r] = new float[axisCount];
            peaks[r] = new float[axisCount];
            ends[r] = new float[axisCount];
            for (var a = 0; a < axisCount; a++)
            {
                starts[r][a] = VariationData.ReadF2Dot14(bytes, at);
                peaks[r][a] = VariationData.ReadF2Dot14(bytes, at + 2);
                ends[r][a] = VariationData.ReadF2Dot14(bytes, at + 4);
                at += 6;
            }
        }

        var subtables = new ItemVariationData[dataCount];
        for (var i = 0; i < dataCount; i++)
        {
            var dataOffset = (int)VariationData.ReadUInt32(bytes, offset + 8 + i * 4);
            subtables[i] = ItemVariationData.Load(bytes, offset + dataOffset);
        }

        return new ItemVariationStore(starts, peaks, ends, subtables);
    }

    /// <summary>Computes the scalar of every region at the given normalized coordinates.</summary>
    public float[] ComputeRegionScalars(float[] coordinates)
    {
        var scalars = new float[regionPeaks.Length];
        for (var r = 0; r < scalars.Length; r++)
        {
            var scalar = 1F;
            var peaks = regionPeaks[r];
            for (var a = 0; a < peaks.Length && scalar != 0; a++)
            {
                var coordinate = a < coordinates.Length ? coordinates[a] : 0F;
                scalar *= TupleVariation.AxisScalar(regionStarts[r][a], peaks[a], regionEnds[r][a], coordinate);
            }

            scalars[r] = scalar;
        }

        return scalars;
    }

    /// <summary>The number of regions a data subtable refers to (the "k" of a CFF2 blend).</summary>
    public int GetRegionIndexCount(int dataIndex)
        => (uint)dataIndex < (uint)data.Length ? data[dataIndex].RegionIndexes.Length : 0;

    /// <summary>The scalars of a data subtable's own regions, in the subtable's region order.</summary>
    public float[] GetSubtableScalars(int dataIndex, float[] regionScalars)
    {
        if ((uint)dataIndex >= (uint)data.Length) return Array.Empty<float>();

        var indexes = data[dataIndex].RegionIndexes;
        var result = new float[indexes.Length];
        for (var i = 0; i < indexes.Length; i++)
            result[i] = indexes[i] < regionScalars.Length ? regionScalars[indexes[i]] : 0F;

        return result;
    }

    /// <summary>The interpolated delta of one delta set; zero for "no variation" or an index out of range.</summary>
    public float GetDelta(int outer, int inner, float[] regionScalars)
    {
        if ((uint)outer >= (uint)data.Length) return 0F;

        var subtable = data[outer];
        if ((uint)inner >= (uint)subtable.ItemCount) return 0F;

        var indexes = subtable.RegionIndexes;
        var row = inner * indexes.Length;
        var delta = 0F;
        for (var i = 0; i < indexes.Length; i++)
        {
            var regionIndex = indexes[i];
            if (regionIndex >= regionScalars.Length) continue;

            var scalar = regionScalars[regionIndex];
            if (scalar != 0) delta += scalar * subtable.Deltas[row + i];
        }

        return delta;
    }

    /// <summary>The interpolated delta for a packed (outer &lt;&lt; 16 | inner) variation index.</summary>
    public float GetDelta(uint variationIndex, float[] regionScalars)
        => variationIndex == NoVariationIndex
            ? 0F
            : GetDelta((int)(variationIndex >> 16), (int)(variationIndex & 0xFFFF), regionScalars);

    private sealed class ItemVariationData
    {
        private ItemVariationData(int itemCount, ushort[] regionIndexes, int[] deltas)
        {
            ItemCount = itemCount;
            RegionIndexes = regionIndexes;
            Deltas = deltas;
        }

        public int ItemCount { get; }

        public ushort[] RegionIndexes { get; }

        public int[] Deltas { get; }

        public static ItemVariationData Load(byte[] bytes, int offset)
        {
            // uint16 itemCount, uint16 wordDeltaCount, uint16 regionIndexCount, uint16 regionIndexes[regionIndexCount],
            // DeltaSet deltaSets[itemCount]
            int itemCount = VariationData.ReadUInt16(bytes, offset);
            int wordDeltaCount = VariationData.ReadUInt16(bytes, offset + 2);
            int regionIndexCount = VariationData.ReadUInt16(bytes, offset + 4);
            var longWords = (wordDeltaCount & 0x8000) != 0;
            var wordCount = wordDeltaCount & 0x7FFF;
            if (wordCount > regionIndexCount)
                throw new InvalidFontFileException("Invalid ItemVariationData word delta count.");

            var regionIndexes = new ushort[regionIndexCount];
            var at = offset + 6;
            for (var i = 0; i < regionIndexCount; i++)
            {
                regionIndexes[i] = VariationData.ReadUInt16(bytes, at);
                at += 2;
            }

            var deltas = new int[itemCount * regionIndexCount];
            var wordSize = longWords ? 4 : 2;
            var shortSize = longWords ? 2 : 1;
            var rowSize = wordCount * wordSize + (regionIndexCount - wordCount) * shortSize;
            VariationData.Check(bytes, at, rowSize * itemCount);
            for (var item = 0; item < itemCount; item++)
            {
                var row = item * regionIndexCount;
                var p = at + item * rowSize;
                for (var i = 0; i < regionIndexCount; i++)
                {
                    if (i < wordCount)
                    {
                        deltas[row + i] = longWords ? VariationData.ReadInt32(bytes, p) : VariationData.ReadInt16(bytes, p);
                        p += wordSize;
                    }
                    else
                    {
                        deltas[row + i] = longWords ? VariationData.ReadInt16(bytes, p) : VariationData.ReadInt8(bytes, p);
                        p += shortSize;
                    }
                }
            }

            return new ItemVariationData(itemCount, regionIndexes, deltas);
        }
    }
}

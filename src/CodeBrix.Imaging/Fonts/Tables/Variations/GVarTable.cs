using System;
using System.Numerics;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The 'gvar' (glyph variations) table: per-glyph tuple variations of TrueType outline points, including the
/// four phantom points that carry the glyph's advance and side bearings.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/gvar
/// </summary>
internal sealed class GVarTable
{
    internal const string TableName = "gvar";

    private const ushort SharedPointNumbers = 0x8000;
    private const ushort TupleCountMask = 0x0FFF;
    private const ushort EmbeddedPeakTuple = 0x8000;
    private const ushort IntermediateRegion = 0x4000;
    private const ushort PrivatePointNumbers = 0x2000;
    private const ushort TupleIndexMask = 0x0FFF;

    private readonly byte[] data;
    private readonly int axisCount;
    private readonly float[][] sharedTuples;
    private readonly int glyphCount;
    private readonly bool longOffsets;
    private readonly int dataArrayOffset;

    private GVarTable(byte[] data, int axisCount, float[][] sharedTuples, int glyphCount, bool longOffsets,
        int dataArrayOffset)
    {
        this.data = data;
        this.axisCount = axisCount;
        this.sharedTuples = sharedTuples;
        this.glyphCount = glyphCount;
        this.longOffsets = longOffsets;
        this.dataArrayOffset = dataArrayOffset;
    }

    public int AxisCount => axisCount;

    public static GVarTable Load(byte[] data)
    {
        // uint16 majorVersion, uint16 minorVersion, uint16 axisCount, uint16 sharedTupleCount,
        // Offset32 sharedTuplesOffset, uint16 glyphCount, uint16 flags, Offset32 glyphVariationDataArrayOffset,
        // Offset16|Offset32 glyphVariationDataOffsets[glyphCount + 1]
        var majorVersion = VariationData.ReadUInt16(data, 0);
        if (majorVersion != 1) throw new InvalidFontFileException($"Unsupported gvar table version {majorVersion}.");

        int axisCount = VariationData.ReadUInt16(data, 4);
        int sharedTupleCount = VariationData.ReadUInt16(data, 6);
        var sharedTuplesOffset = (int)VariationData.ReadUInt32(data, 8);
        int glyphCount = VariationData.ReadUInt16(data, 12);
        var flags = VariationData.ReadUInt16(data, 14);
        var dataArrayOffset = (int)VariationData.ReadUInt32(data, 16);

        var shared = new float[sharedTupleCount][];
        for (var i = 0; i < sharedTupleCount; i++)
        {
            shared[i] = new float[axisCount];
            for (var a = 0; a < axisCount; a++)
                shared[i][a] = VariationData.ReadF2Dot14(data, sharedTuplesOffset + (i * axisCount + a) * 2);
        }

        var longOffsets = (flags & 1) != 0;
        VariationData.Check(data, 20, (glyphCount + 1) * (longOffsets ? 4 : 2));
        return new GVarTable(data, axisCount, shared, glyphCount, longOffsets, dataArrayOffset);
    }

    /// <summary>
    /// Computes the summed, scalar-weighted deltas of one glyph's points at the given normalized coordinates.
    /// </summary>
    /// <param name="glyphId">The glyph.</param>
    /// <param name="coordinates">Normalized (post-avar, F2Dot14-rounded) coordinates, one per fvar axis.</param>
    /// <param name="original">The glyph's default point positions, phantom points last.</param>
    /// <param name="endPoints">
    /// Contour end points for IUP (a simple glyph), or an empty span for a composite glyph (its points are
    /// component offsets and never interpolated).
    /// </param>
    /// <returns>One delta per point, or null when the glyph has no variation data or every tuple is inactive.</returns>
    public Vector2[] GetDeltas(int glyphId, float[] coordinates, ReadOnlySpan<Vector2> original,
        ReadOnlySpan<ushort> endPoints)
    {
        if ((uint)glyphId >= (uint)glyphCount) return null;

        int start;
        int end;
        if (longOffsets)
        {
            start = (int)VariationData.ReadUInt32(data, 20 + glyphId * 4);
            end = (int)VariationData.ReadUInt32(data, 20 + (glyphId + 1) * 4);
        }
        else
        {
            start = VariationData.ReadUInt16(data, 20 + glyphId * 2) * 2;
            end = VariationData.ReadUInt16(data, 20 + (glyphId + 1) * 2) * 2;
        }

        if (end <= start) return null;

        var pointCount = original.Length;
        var glyphData = dataArrayOffset + start;

        // GlyphVariationData: uint16 tupleVariationCount, Offset16 dataOffset, TupleVariationHeader[]
        var tupleVariationCount = VariationData.ReadUInt16(data, glyphData);
        var serialized = glyphData + VariationData.ReadUInt16(data, glyphData + 2);
        var tupleCount = tupleVariationCount & TupleCountMask;

        ushort[] sharedPoints = null;
        var hasSharedPoints = (tupleVariationCount & SharedPointNumbers) != 0;
        if (hasSharedPoints) sharedPoints = TupleVariation.DecodePointNumbers(data, ref serialized);

        Vector2[] result = null;
        var header = glyphData + 4;
        var peak = new float[axisCount];
        float[] startTuple = null;
        float[] endTuple = null;
        for (var t = 0; t < tupleCount; t++)
        {
            // TupleVariationHeader: uint16 variationDataSize, uint16 tupleIndex, [peak], [start, end]
            int variationDataSize = VariationData.ReadUInt16(data, header);
            var tupleIndex = VariationData.ReadUInt16(data, header + 2);
            header += 4;

            if ((tupleIndex & EmbeddedPeakTuple) != 0)
            {
                for (var a = 0; a < axisCount; a++) peak[a] = VariationData.ReadF2Dot14(data, header + a * 2);
                header += axisCount * 2;
            }
            else
            {
                var sharedIndex = tupleIndex & TupleIndexMask;
                if (sharedIndex >= sharedTuples.Length)
                    throw new InvalidFontFileException("gvar tuple refers to a missing shared tuple.");

                Array.Copy(sharedTuples[sharedIndex], peak, axisCount);
            }

            var intermediate = (tupleIndex & IntermediateRegion) != 0;
            if (intermediate)
            {
                startTuple ??= new float[axisCount];
                endTuple ??= new float[axisCount];
                for (var a = 0; a < axisCount; a++)
                {
                    startTuple[a] = VariationData.ReadF2Dot14(data, header + a * 2);
                    endTuple[a] = VariationData.ReadF2Dot14(data, header + (axisCount + a) * 2);
                }

                header += axisCount * 4;
            }

            var tupleData = serialized;
            serialized += variationDataSize;

            var scalar = TupleVariation.TupleScalar(peak, intermediate ? startTuple : null,
                intermediate ? endTuple : null, coordinates);
            if (scalar == 0) continue;

            var points = (tupleIndex & PrivatePointNumbers) != 0
                ? TupleVariation.DecodePointNumbers(data, ref tupleData)
                : sharedPoints;

            var deltaCount = points?.Length ?? pointCount;
            var xs = TupleVariation.DecodeDeltas(data, ref tupleData, deltaCount);
            var ys = TupleVariation.DecodeDeltas(data, ref tupleData, deltaCount);

            result ??= new Vector2[pointCount];
            if (points is null)
            {
                for (var i = 0; i < pointCount && i < deltaCount; i++) result[i] += scalar * new Vector2(xs[i], ys[i]);

                continue;
            }

            var tupleDeltas = new Vector2[pointCount];
            var touched = new bool[pointCount];
            for (var i = 0; i < points.Length; i++)
            {
                int p = points[i];
                if (p >= pointCount) continue;

                tupleDeltas[p] = new Vector2(xs[i], ys[i]);
                touched[p] = true;
            }

            if (!endPoints.IsEmpty) TupleVariation.InterpolateUntouched(original, endPoints, tupleDeltas, touched);

            for (var i = 0; i < pointCount; i++) result[i] += scalar * tupleDeltas[i];
        }

        return result;
    }
}
